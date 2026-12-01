using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public sealed class SolicitudTalentoService : ISolicitudTalentoService
{
    private const int MaximoCodigos = 50;
    private readonly ApplicationDbContext _db;
    private readonly ILogger<SolicitudTalentoService> _logger;

    public SolicitudTalentoService(ApplicationDbContext db, ILogger<SolicitudTalentoService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<Resultado<IReadOnlyList<SolicitudTalentoDto>>> CrearAsync(
        int usuarioId, CrearSolicitudesTalentoDto dto, CancellationToken ct = default)
    {
        var empresa = await _db.UsuariosEmpresa.AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId && m.Usuario.Activo)
            .Select(m => new { m.EmpresaId, m.Empresa.EstadoValidacion })
            .SingleOrDefaultAsync(ct);
        if (empresa is null || empresa.EstadoValidacion != EstadosValidacion.Aprobada)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Prohibido(
                "Tu empresa aún no ha sido aprobada por la OMIL. Podrás solicitar información cuando sea validada.");

        if (dto.CodigosTalento is null
            || dto.CodigosTalento.Count is < 1 or > MaximoCodigos
            || dto.CodigosTalento.Any(string.IsNullOrWhiteSpace))
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.CodigosTalento), "Incluye entre 1 y 50 códigos de talento válidos.");

        var codigos = dto.CodigosTalento.Select(c => c.Trim()).ToList();
        if (codigos.Distinct(StringComparer.Ordinal).Count() != codigos.Count)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.CodigosTalento), "No repitas códigos de talento en la misma solicitud.");

        var perfiles = new List<(string Codigo, int PerfilId)>(codigos.Count);
        foreach (var codigo in codigos)
        {
            if (!CodigoTalento.TryParse(codigo, out var perfilId))
                return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                    nameof(dto.CodigosTalento), "Incluye entre 1 y 50 códigos de talento válidos.");
            perfiles.Add((codigo, perfilId));
        }

        var disponibles = await _db.Vitrina.AsNoTracking()
            .Where(t => codigos.Contains(t.CodigoTalento))
            .Select(t => t.CodigoTalento)
            .ToListAsync(ct);
        if (disponibles.Count != codigos.Count)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.CodigosTalento), "Uno o más talentos ya no están disponibles en la vitrina.");

        var perfilIds = perfiles.Select(p => p.PerfilId).ToList();
        var yaSolicitados = await _db.SolicitudesTalento.AsNoTracking()
            .AnyAsync(s => s.EmpresaId == empresa.EmpresaId
                && s.ProcesoActivo
                && perfilIds.Contains(s.PerfilLaboralId), ct);
        if (yaSolicitados)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Conflicto(
                "Ya existe una solicitud activa para uno o más talentos seleccionados.");

        var ahora = DateTimeOffset.UtcNow;
        var solicitudes = perfiles.Select(p => new SolicitudTalento
        {
            EmpresaId = empresa.EmpresaId,
            PerfilLaboralId = p.PerfilId,
            Estado = EstadosSolicitudTalento.PendienteOmil,
            ProcesoActivo = true,
            FechaSolicitudUtc = ahora,
        }).ToList();

        _db.SolicitudesTalento.AddRange(solicitudes);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            _logger.LogWarning(ex,
                "Solicitud concurrente duplicada para empresa {EmpresaId}", empresa.EmpresaId);
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Conflicto(
                "Ya existe una solicitud activa para uno o más talentos seleccionados.");
        }

        var codigoPorPerfil = perfiles.ToDictionary(p => p.PerfilId, p => p.Codigo);
        var respuesta = solicitudes.Select(s => new SolicitudTalentoDto(
            s.Id,
            codigoPorPerfil[s.PerfilLaboralId],
            s.Estado,
            s.ProcesoActivo,
            s.FechaSolicitudUtc)).ToList();

        _logger.LogInformation(
            "Usuario {UsuarioId} registró {Cantidad} solicitudes de talento para la empresa {EmpresaId}",
            usuarioId, respuesta.Count, empresa.EmpresaId);

        return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Ok(respuesta);
    }
}
