using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

/// <summary>
/// Métricas de empleabilidad para la OMIL (PB_16, RF_08). Solo conteos agregados: ningún dato
/// identifica a un vecino. La cifra de contratados acogidos a la Ley 21.015 (dato de salud) se
/// oculta cuando es tan baja que permitiría reconocer a las personas.
/// </summary>
public sealed class EstadisticasService : IEstadisticasService
{
    /// <summary>Cifras de 1 a este valor se informan como null (supresión de celdas pequeñas).</summary>
    public const int UmbralSupresion = 4;

    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _reloj;
    private readonly IAuditoriaDatosService _auditoria;

    public EstadisticasService(ApplicationDbContext db, TimeProvider reloj, IAuditoriaDatosService auditoria)
    {
        _db = db;
        _reloj = reloj;
        _auditoria = auditoria;
    }

    /// <summary>Cuántos nombres se muestran en cada ranking.</summary>
    public const int TamanoRanking = 5;

    public async Task<EstadisticasEmpleabilidadDto> ObtenerAsync(
        DateOnly? desde = null, DateOnly? hasta = null, CancellationToken ct = default)
    {
        var solicitudes = SolicitudesEnRango(desde, hasta);

        var talentosEnVitrina = await _db.Vitrina.CountAsync(ct);
        var vecinosAprobados = await _db.Usuarios.CountAsync(u =>
            u.TipoUsuario == Roles.Vecino && u.Activo && u.EstadoValidacion == EstadosValidacion.Aprobada, ct);
        var empresasAprobadas = await _db.Empresas.CountAsync(e =>
            e.EstadoValidacion == EstadosValidacion.Aprobada, ct);

        var conteos = await solicitudes
            .GroupBy(s => s.Estado)
            .Select(g => new { Estado = g.Key, Cantidad = g.Count() })
            .ToListAsync(ct);
        var porEstado = EstadosSolicitudTalento.Todos.ToDictionary(
            e => e, e => conteos.Where(c => c.Estado == e).Sum(c => c.Cantidad));
        var total = porEstado.Values.Sum();
        var contratados = porEstado[EstadosSolicitudTalento.Colocado];
        // Al colocar, las demás solicitudes activas del perfil se cierran solas: no son procesos
        // fallidos y no cuentan en el denominador de la tasa.
        var cierresAutomaticos = await solicitudes.CountAsync(s =>
            s.Estado == EstadosSolicitudTalento.CerradoSinColocacion
            && s.MotivoCierre == IntermediacionService.MotivoCierrePorColocacion, ct);
        var finalizadas = porEstado[EstadosSolicitudTalento.Colocado]
            + porEstado[EstadosSolicitudTalento.CerradoSinColocacion] - cierresAutomaticos;

        // Días desde la solicitud hasta que la OMIL registró la colocación (según la bitácora).
        var tiempos = await solicitudes.SelectMany(s => s.Bitacora)
            .Where(b => b.EstadoNuevo == EstadosSolicitudTalento.Colocado)
            .Select(b => new { FechaUtc = b.FechaRegistro, b.Solicitud.FechaSolicitudUtc })
            .ToListAsync(ct);
        double? diasPromedio = tiempos.Count == 0
            ? null
            : Math.Round(tiempos.Average(t => (t.FechaUtc - t.FechaSolicitudUtc).TotalDays), 1, MidpointRounding.AwayFromZero);

        // Ley 21.015: solo cuenta a quien mantiene vigente el consentimiento de inclusión laboral.
        // Siempre sobre todo el período, nunca sobre el rango: restar dos rangos que difieren en
        // un día revelaría a una persona aunque cada cifra de 1 a 4 se oculte (dato de salud).
        var contratadosLey = await _db.SolicitudesTalento
            .Where(s => s.Estado == EstadosSolicitudTalento.Colocado
                && s.PerfilLaboral.DiscapacidadLey21015 == true
                && s.PerfilLaboral.Usuario.Activo
                && _db.Consentimientos
                    .Where(c => c.UsuarioId == s.PerfilLaboral.UsuarioId && c.Tipo == TiposConsentimiento.InclusionLaboral)
                    .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                    .Select(c => c.Aceptado)
                    .FirstOrDefault())
            .Select(s => s.PerfilLaboralId)
            .Distinct()
            .CountAsync(ct);

        // Rankings: qué perfiles piden las empresas (no identifican a nadie: carrera y competencia).
        var carreras = (await solicitudes
            .GroupBy(s => s.PerfilLaboral.CarreraOcupacion)
            .Select(g => new { Nombre = g.Key, Cantidad = g.Count() })
            .OrderByDescending(c => c.Cantidad).ThenBy(c => c.Nombre)
            .Take(TamanoRanking)
            .ToListAsync(ct))
            .Select(c => new ConteoDto(c.Nombre, c.Cantidad))
            .ToList();
        // ponytail: las competencias se guardan como texto separado por comas y se cuentan en memoria;
        // basta con miles de solicitudes. Si crece, normalizarlas en una tabla.
        var competencias = (await solicitudes.Select(s => s.PerfilLaboral.CompetenciasTecnicas).ToListAsync(ct))
            .SelectMany(TalentoVitrinaMapper.Separar)
            .GroupBy(c => c, TalentoService.SinTildesNiMayusculas)
            .Select(g => new ConteoDto(g.First(), g.Count()))
            .OrderByDescending(c => c.Cantidad).ThenBy(c => c.Nombre, TalentoService.SinTildesNiMayusculas)
            .Take(TamanoRanking)
            .ToList();

        // Días desde la solicitud hasta la primera acción de la OMIL registrada en la bitácora.
        var primeras = await solicitudes
            .Select(s => new
            {
                s.FechaSolicitudUtc,
                Primera = s.Bitacora.Where(b => b.ActorRol == Roles.AdminOmil).Min(b => (DateTimeOffset?)b.FechaRegistro),
            })
            .Where(x => x.Primera != null)
            .ToListAsync(ct);
        double? diasPrimeraGestion = primeras.Count == 0
            ? null
            : Math.Round(primeras.Average(x => (x.Primera!.Value - x.FechaSolicitudUtc).TotalDays), 1, MidpointRounding.AwayFromZero);

        return new EstadisticasEmpleabilidadDto(
            talentosEnVitrina,
            vecinosAprobados,
            empresasAprobadas,
            total,
            porEstado,
            contratados,
            finalizadas == 0 ? null : Math.Round(contratados / (double)finalizadas, 4, MidpointRounding.AwayFromZero),
            diasPromedio,
            Suprimir(contratadosLey),
            _reloj.GetUtcNow(),
            desde,
            hasta,
            carreras,
            competencias,
            diasPrimeraGestion);
    }

    /// <summary>Solicitudes creadas entre desde y hasta (ambos incluidos; null = sin límite).</summary>
    private IQueryable<SolicitudTalento> SolicitudesEnRango(DateOnly? desde, DateOnly? hasta)
    {
        // ponytail: días en UTC (Chile está 3-4 h atrás); una solicitud de la noche puede caer en el
        // día siguiente. Pasar a la zona America/Santiago si la OMIL lo nota en los cortes.
        var solicitudes = _db.SolicitudesTalento.AsQueryable();
        if (desde is { } d)
        {
            var inicio = new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            solicitudes = solicitudes.Where(s => s.FechaSolicitudUtc >= inicio);
        }
        if (hasta is { } h)
        {
            var fin = new DateTimeOffset(h.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            solicitudes = solicitudes.Where(s => s.FechaSolicitudUtc < fin);
        }
        return solicitudes;
    }

    /// <summary>
    /// Libro con cuatro hojas: Resumen (las mismas cifras de <see cref="ObtenerAsync"/>, incluida la
    /// regla de la Ley 21.015), Solicitudes del rango, Empresas y Talentos de la vitrina. Ninguna hoja
    /// lleva nombre, RUN, correo ni teléfono de un vecino: los talentos van por código TAL y salen de
    /// vw_cv_ciego, que ya excluye a quien no tiene consentimiento o no está aprobado.
    /// </summary>
    public async Task<byte[]> GenerarExcelAsync(int adminId, DateOnly? desde, DateOnly? hasta, CancellationToken ct = default)
    {
        var e = await ObtenerAsync(desde, hasta, ct);
        var solicitudes = await SolicitudesEnRango(desde, hasta)
            .OrderBy(s => s.Id)
            .Select(s => new
            {
                s.PerfilLaboralId,
                s.Empresa.RazonSocial,
                s.Estado,
                s.EtapaEmpresa,
                s.FechaSolicitudUtc,
                s.FechaUltimaActualizacionUtc,
            })
            .ToListAsync(ct);
        var empresas = await _db.Empresas
            .OrderBy(x => x.RazonSocial)
            .Select(x => new { x.RazonSocial, x.RutEmpresa, x.EstadoValidacion, x.FechaRegistro })
            .ToListAsync(ct);
        var talentos = await _db.Vitrina
            .OrderBy(t => t.CodigoTalento)
            .Select(t => new { t.CodigoTalento, t.CarreraOcupacion, t.NivelEducacional, t.AnosExperiencia })
            .ToListAsync(ct);

        // ponytail: el libro se arma entero en memoria; sobra para miles de filas. Con cientos de miles,
        // pasar a OpenXML en streaming (o al menos quitar AdjustToContents).
        using var libro = new XLWorkbook();
        var resumen = new List<object?[]>
        {
            new object?[] { "Desde", desde?.ToString("yyyy-MM-dd") ?? "Sin límite" },
            new object?[] { "Hasta", hasta?.ToString("yyyy-MM-dd") ?? "Sin límite" },
            new object?[] { "Generado (UTC)", e.GeneradoUtc.UtcDateTime },
            new object?[] { "Talentos en vitrina (hoy)", e.TalentosEnVitrina },
            new object?[] { "Vecinos aprobados (hoy)", e.VecinosAprobados },
            new object?[] { "Empresas aprobadas (hoy)", e.EmpresasAprobadas },
            new object?[] { "Solicitudes del rango", e.SolicitudesTotales },
        };
        resumen.AddRange(e.SolicitudesPorEstado.Select(p => new object?[] { $"Solicitudes {p.Key}", p.Value }));
        resumen.Add(["Tasa de contratación", e.TasaContratacion]);
        resumen.Add(["Días promedio a la contratación", e.DiasPromedioSolicitudAContratacion]);
        resumen.Add(["Días promedio a la primera gestión OMIL", e.DiasPromedioPrimeraGestion]);
        // Misma regla que el panel: todo el período y oculta de 1 a 4 (dato de salud).
        resumen.Add(["Contratados Ley 21.015 (todo el período)",
            e.ContratadosLey21015 is { } ley ? ley : $"Entre 1 y {UmbralSupresion} (oculto)"]);
        resumen.Add(["Hojas Empresas y Talentos", "Total actual, sin acotar por fecha"]);
        resumen.AddRange(e.CarrerasMasSolicitadas.Select(c => new object?[] { $"Carrera solicitada: {c.Nombre}", c.Cantidad }));
        resumen.AddRange(e.CompetenciasMasSolicitadas.Select(c => new object?[] { $"Competencia solicitada: {c.Nombre}", c.Cantidad }));
        Hoja(libro, "Resumen", ["Indicador", "Valor"], resumen);
        Hoja(libro, "Solicitudes", ["Código talento", "Empresa", "Estado", "Etapa empresa", "Fecha solicitud (UTC)", "Última actualización (UTC)"],
            solicitudes.Select(s => new object?[]
            {
                CodigoTalento.Formatear(s.PerfilLaboralId), s.RazonSocial, s.Estado, s.EtapaEmpresa,
                s.FechaSolicitudUtc.UtcDateTime, s.FechaUltimaActualizacionUtc.UtcDateTime,
            }));
        Hoja(libro, "Empresas", ["Razón social", "RUT", "Estado", "Fecha registro (UTC)"],
            empresas.Select(x => new object?[] { x.RazonSocial, x.RutEmpresa, x.EstadoValidacion, x.FechaRegistro }));
        Hoja(libro, "Talentos", ["Código talento", "Carrera u ocupación", "Nivel educacional", "Años de experiencia"],
            talentos.Select(t => new object?[] { t.CodigoTalento, t.CarreraOcupacion, t.NivelEducacional, t.AnosExperiencia }));

        using var salida = new MemoryStream();
        libro.SaveAs(salida);
        await _auditoria.RegistrarAsync(adminId, Roles.AdminOmil, "Exportacion", "ReporteExcel",
            $"{desde?.ToString("yyyy-MM-dd") ?? "inicio"}..{hasta?.ToString("yyyy-MM-dd") ?? "hoy"}", "ReporteGestionOMIL", ct);
        return salida.ToArray();
    }

    // Value con texto lo guarda como texto, nunca como fórmula: "=HYPERLINK(...)" de una razón social no se ejecuta.
    private static void Hoja(XLWorkbook libro, string nombre, string[] encabezados, IEnumerable<object?[]> filas)
    {
        var hoja = libro.Worksheets.Add(nombre);
        for (var c = 0; c < encabezados.Length; c++) hoja.Cell(1, c + 1).Value = encabezados[c];
        hoja.Row(1).Style.Font.Bold = true;
        var f = 2;
        foreach (var fila in filas)
        {
            for (var c = 0; c < fila.Length; c++) hoja.Cell(f, c + 1).Value = XLCellValue.FromObject(fila[c]);
            f++;
        }
        hoja.Columns().AdjustToContents();
    }

    /// <summary>0 se informa tal cual; de 1 a <see cref="UmbralSupresion"/> se oculta (null).</summary>
    public static int? Suprimir(int cantidad) =>
        cantidad is > 0 and <= UmbralSupresion ? null : cantidad;
}
