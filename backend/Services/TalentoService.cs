using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public class TalentoService : ITalentoService
{
    private static readonly JsonSerializerOptions OpcionesJson = new(JsonSerializerDefaults.Web);
    private readonly ApplicationDbContext _db;
    private readonly ILogger<TalentoService> _logger;

    public TalentoService(ApplicationDbContext db, ILogger<TalentoService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<Resultado<PaginaDto<TalentoDto>>> BuscarAsync(int usuarioId, FiltrosVitrinaDto f, CancellationToken ct = default)
    {
        // Se revisa en la BD (no en el token) porque la OMIL puede aprobar o rechazar
        // la empresa mientras el token sigue vigente.
        var empresaAprobada = await _db.UsuariosEmpresa.AnyAsync(m =>
            m.UsuarioId == usuarioId
            && m.Usuario.Activo
            && m.Empresa.EstadoValidacion == EstadosValidacion.Aprobada, ct);
        if (!empresaAprobada)
            return Resultado<PaginaDto<TalentoDto>>.Prohibido(
                "Tu empresa aún no ha sido aprobada por la OMIL. Podrás buscar talentos cuando sea validada.");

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
            consulta = consulta.Where(t => t.DiscapacidadLey21015);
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

        return Resultado<PaginaDto<TalentoDto>>.Ok(new PaginaDto<TalentoDto>(
            f.Pagina,
            f.TamanoPagina,
            total,
            (int)Math.Ceiling(total / (double)f.TamanoPagina),
            pagina.Select(t => new TalentoDto(
                t.CodigoTalento, t.CarreraOcupacion, t.NivelEducacional, t.AnosExperiencia,
                Separar(t.CompetenciasTecnicas), Separar(t.Idiomas),
                Deserializar<AntecedenteEducacionalAnonimoDto>(t.AntecedentesEducacionalesJson),
                Deserializar<ExperienciaLaboralAnonimaDto>(t.ExperienciasLaboralesJson),
                t.DiscapacidadLey21015, t.RangoRenta)).ToList()));
    }

    private static string? Texto(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();

    private static IEnumerable<string> Terminos(IEnumerable<string>? valores) =>
        (valores ?? []).Select(Texto).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase);

    private static IReadOnlyList<string> Separar(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? []
            : texto.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static IReadOnlyList<T> Deserializar<T>(string json) =>
        JsonSerializer.Deserialize<List<T>>(json, OpcionesJson) ?? [];
}
