using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public class TalentoService : ITalentoService
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _reloj;
    private readonly ILogger<TalentoService> _logger;

    public TalentoService(ApplicationDbContext db, TimeProvider reloj, ILogger<TalentoService> logger)
    {
        _db = db;
        _reloj = reloj;
        _logger = logger;
    }

    // Igual que la vista (Latin1_General_CI_AI): "Inglés" e "ingles" son la misma competencia.
    internal static readonly StringComparer SinTildesNiMayusculas = StringComparer.Create(
        System.Globalization.CultureInfo.InvariantCulture,
        System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace);

    private const string EmpresaNoAprobada =
        "Tu empresa aún no ha sido aprobada por la OMIL. Podrás buscar talentos cuando sea validada.";

    public async Task<Resultado<PaginaDto<TalentoResumenDto>>> BuscarAsync(int usuarioId, FiltrosVitrinaDto f, CancellationToken ct = default)
    {
        if (!await EmpresaHabilitadaAsync(usuarioId, ct))
            return Resultado<PaginaDto<TalentoResumenDto>>.Prohibido(EmpresaNoAprobada);

        // Solo la vista anonimizada: las empresas nunca consultan las tablas con PII.
        // En SQL Server las columnas de texto son CI_AI (V9): "ingles" encuentra "Inglés".
        var consulta = _db.Vitrina.AsNoTracking();

        if (Texto(f.Carrera) is { } carrera)
            consulta = consulta.Where(t => t.CarreraOcupacion.Contains(carrera));
        if (Texto(f.NivelEducacional) is { } nivel)
            consulta = consulta.Where(t => t.NivelEducacional == nivel);
        foreach (var competencia in Terminos(f.Competencias))
            consulta = consulta.Where(t => t.CompetenciasTecnicas != null && t.CompetenciasTecnicas.Contains(competencia));
        foreach (var idioma in Terminos(f.Idiomas))
            consulta = consulta.Where(t => t.Idiomas != null && t.Idiomas.Contains(idioma));
        if (f.AnosExperienciaMinimo is { } anos)
            consulta = consulta.Where(t => t.AnosExperiencia >= anos);
        if (f.SoloLey21015)
            consulta = consulta.Where(t => t.DiscapacidadLey21015 == true);
        if (f.RentaMaxima is { } renta)
        {
            var rangoMaximo = RangosRenta.RangoMaximoPara(renta);
            var incluirNoInformada = f.IncluirRentaNoInformada;
            consulta = consulta.Where(t =>
                (t.RangoRentaOrden >= 1 && t.RangoRentaOrden <= rangoMaximo)
                || (incluirNoInformada && t.RangoRentaOrden == RangosRenta.NoInformada));
        }

        var total = await consulta.CountAsync(ct);
        var pagina = await consulta
            .OrderByDescending(t => t.AnosExperiencia).ThenBy(t => t.CodigoTalento)
            .Skip((f.Pagina - 1) * f.TamanoPagina)
            .Take(f.TamanoPagina)
            .ToListAsync(ct);

        _logger.LogInformation("Usuario {UsuarioId} buscó en la vitrina: {Total} resultados", usuarioId, total);
        await AuditarAsync(usuarioId, pagina, ct);

        return Resultado<PaginaDto<TalentoResumenDto>>.Ok(new PaginaDto<TalentoResumenDto>(
            f.Pagina,
            f.TamanoPagina,
            total,
            (int)Math.Ceiling(total / (double)f.TamanoPagina),
            pagina.Select(TalentoVitrinaMapper.AResumen).ToList()));
    }

    public async Task<Resultado<TalentoResumenDto>> ObtenerAsync(int usuarioId, string codigoTalento, CancellationToken ct = default)
    {
        if (!await EmpresaHabilitadaAsync(usuarioId, ct))
            return Resultado<TalentoResumenDto>.Prohibido(EmpresaNoAprobada);

        var codigo = codigoTalento.Trim().ToUpperInvariant();
        var talento = await _db.Vitrina.AsNoTracking().FirstOrDefaultAsync(t => t.CodigoTalento == codigo, ct);
        if (talento is null)
            return Resultado<TalentoResumenDto>.NoEncontrado("El talento no existe o ya no está publicado en la vitrina.");

        await AuditarAsync(usuarioId, [talento], ct);
        return Resultado<TalentoResumenDto>.Ok(TalentoVitrinaMapper.AResumen(talento));
    }

    public async Task<Resultado<IReadOnlyList<string>>> CompetenciasAsync(int usuarioId, CancellationToken ct = default)
    {
        if (!await EmpresaHabilitadaAsync(usuarioId, ct))
            return Resultado<IReadOnlyList<string>>.Prohibido(EmpresaNoAprobada);

        // ponytail: trae la columna de todos los perfiles publicados y separa en memoria; con 5.000
        // perfiles es una consulta liviana. Si la vitrina crece mucho, normalizar competencias en una tabla.
        var columnas = await _db.Vitrina.AsNoTracking()
            .Where(t => t.CompetenciasTecnicas != null)
            .Select(t => t.CompetenciasTecnicas)
            .ToListAsync(ct);
        IReadOnlyList<string> catalogo = columnas
            .SelectMany(TalentoVitrinaMapper.Separar)
            .Distinct(SinTildesNiMayusculas)
            .Order(SinTildesNiMayusculas)
            .ToList();
        return Resultado<IReadOnlyList<string>>.Ok(catalogo);
    }

    // Se revisa en la BD (no en el token) porque la OMIL puede aprobar o rechazar
    // la empresa mientras el token sigue vigente.
    private Task<bool> EmpresaHabilitadaAsync(int usuarioId, CancellationToken ct) =>
        _db.UsuariosEmpresa.AnyAsync(m =>
            m.UsuarioId == usuarioId
            && m.Usuario.Activo
            && m.Empresa.EstadoValidacion == EstadosValidacion.Aprobada
            && _db.Consentimientos
                .Where(c => c.UsuarioId == m.UsuarioId && c.Tipo == TiposConsentimiento.DatosPersonales)
                .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                .Select(c => c.Aceptado).FirstOrDefault(), ct);

    private async Task AuditarAsync(int usuarioId, IReadOnlyCollection<TalentoVitrina> talentos, CancellationToken ct)
    {
        foreach (var talento in talentos)
            await _db.AuditoriaAccesoDatos.AddAsync(new AuditoriaAccesoDatos
            {
                ActorUsuarioId = usuarioId,
                ActorRol = Roles.Empresa,
                Accion = "BusquedaCiega",
                Recurso = "Talento",
                RecursoId = talento.CodigoTalento,
                Finalidad = "IntermediacionLaboral",
                FechaUtc = _reloj.GetUtcNow().UtcDateTime,
            }, ct);
        if (talentos.Count > 0) await _db.SaveChangesAsync(ct);
    }

    private static string? Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static IEnumerable<string> Terminos(IEnumerable<string>? valores) =>
        (valores ?? []).Select(Texto).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase);

}

internal static class TalentoVitrinaMapper
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);

    public static TalentoDto ADto(TalentoVitrina talento) => new(
        talento.CodigoTalento,
        talento.ResumenLaboral,
        talento.CarreraOcupacion,
        talento.NivelEducacional,
        talento.AnosExperiencia,
        Separar(talento.CompetenciasTecnicas),
        Deserializar<IdiomaPerfilDto>(talento.IdiomasJson),
        Deserializar<AntecedenteEducacionalAnonimoDto>(talento.AntecedentesEducacionalesJson),
        Deserializar<ExperienciaLaboralAnonimaDto>(talento.ExperienciasLaboralesJson),
        Deserializar<CursoComplementarioAnonimoDto>(talento.CursosComplementariosJson),
        talento.DiscapacidadLey21015,
        talento.RangoRenta);

    // La vitrina publica el resumen; empleador, descripción y cursos quedan para /cv-ciego.
    public static TalentoResumenDto AResumen(TalentoVitrina talento)
    {
        var cv = ADto(talento);
        return new(cv.CodigoTalento, cv.ResumenLaboral, cv.CarreraOcupacion, cv.NivelEducacional,
            cv.AnosExperiencia, cv.Competencias, cv.Idiomas, cv.AntecedentesEducacionales,
            cv.ExperienciasLaborales
                .Select(e => new ExperienciaResumidaDto(e.Cargo, e.AnioInicio, e.AnioTermino, e.ActualmenteTrabajando))
                .ToList(),
            cv.DiscapacidadLey21015, cv.RangoRenta);
    }

    internal static IReadOnlyList<string> Separar(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? []
            : texto.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static IReadOnlyList<T> Deserializar<T>(string json) =>
        JsonSerializer.Deserialize<List<T>>(json, OpcionesJson) ?? [];
}
