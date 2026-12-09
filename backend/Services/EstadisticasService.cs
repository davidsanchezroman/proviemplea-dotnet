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

    public EstadisticasService(ApplicationDbContext db, TimeProvider reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    /// <summary>Cuántos nombres se muestran en cada ranking.</summary>
    public const int TamanoRanking = 5;

    public async Task<EstadisticasEmpleabilidadDto> ObtenerAsync(
        DateOnly? desde = null, DateOnly? hasta = null, CancellationToken ct = default)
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

    /// <summary>0 se informa tal cual; de 1 a <see cref="UmbralSupresion"/> se oculta (null).</summary>
    public static int? Suprimir(int cantidad) =>
        cantidad is > 0 and <= UmbralSupresion ? null : cantidad;
}
