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
    private readonly TimeProvider _reloj;

    public SolicitudTalentoService(
        ApplicationDbContext db, ILogger<SolicitudTalentoService> logger, TimeProvider reloj)
    {
        _db = db;
        _logger = logger;
        _reloj = reloj;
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

    public async Task<Resultado<SolicitudTalentoAutorizadaDto>> AutorizarAsync(
        int adminId, int solicitudId, CancellationToken ct = default)
    {
        var solicitud = await _db.SolicitudesTalento
            .Include(s => s.PerfilLaboral)
            .SingleOrDefaultAsync(s => s.Id == solicitudId, ct);
        if (solicitud is null)
            return Resultado<SolicitudTalentoAutorizadaDto>.NoEncontrado(
                "No existe una solicitud de talento con ese id.");
        if (!solicitud.ProcesoActivo || solicitud.Estado != EstadosSolicitudTalento.PendienteOmil)
            return Resultado<SolicitudTalentoAutorizadaDto>.Conflicto(
                "La solicitud ya fue resuelta o el proceso ya no está activo.");

        var vecinoHabilitado = await _db.Usuarios.AnyAsync(u =>
            u.Id == solicitud.PerfilLaboral.UsuarioId
            && u.TipoUsuario == Roles.Vecino
            && u.Activo
            && u.EstadoValidacion == EstadosValidacion.Aprobada, ct);
        if (!vecinoHabilitado)
            return Resultado<SolicitudTalentoAutorizadaDto>.Conflicto(
                "No se puede autorizar la entrega: el perfil ya no está habilitado en la vitrina.");

        var consentimientoVigente = await _db.Consentimientos
            .Where(c => c.UsuarioId == solicitud.PerfilLaboral.UsuarioId
                && c.Tipo == TiposConsentimiento.DatosPersonales)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .Select(c => (bool?)c.Aceptado)
            .FirstOrDefaultAsync(ct);
        if (consentimientoVigente != true)
            return Resultado<SolicitudTalentoAutorizadaDto>.Conflicto(
                "No se puede autorizar la entrega: el vecino no tiene consentimiento vigente para mostrar sus datos.");

        var ahora = _reloj.GetUtcNow();
        solicitud.Estado = EstadosSolicitudTalento.Autorizada;
        solicitud.FechaAutorizacionUtc = ahora;
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = adminId,
            ActorRol = Roles.AdminOmil,
            Accion = "AutorizacionCvCiego",
            Recurso = "SolicitudTalento",
            RecursoId = solicitud.Id.ToString(),
            Finalidad = "EntregaCvCiegoOMIL",
            FechaUtc = ahora.UtcDateTime,
        });

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Autorización concurrente de la solicitud {SolicitudId}", solicitudId);
            return Resultado<SolicitudTalentoAutorizadaDto>.Conflicto(
                "La solicitud fue modificada por otro administrador. Actualiza su estado e inténtalo nuevamente.");
        }

        var codigo = CodigoTalento.Formatear(solicitud.PerfilLaboralId);
        _logger.LogInformation(
            "Admin {AdminId} autorizó la entrega del CV ciego para la solicitud {SolicitudId}",
            adminId, solicitud.Id);
        return Resultado<SolicitudTalentoAutorizadaDto>.Ok(new SolicitudTalentoAutorizadaDto(
            solicitud.Id, codigo, solicitud.Estado, solicitud.ProcesoActivo, ahora));
    }

    public async Task<IReadOnlyList<SolicitudTalentoAdminDto>> ListarPendientesAsync(CancellationToken ct = default) =>
        await _db.SolicitudesTalento.AsNoTracking()
            .Where(s => s.ProcesoActivo && s.Estado == EstadosSolicitudTalento.PendienteOmil)
            .OrderBy(s => s.FechaSolicitudUtc).ThenBy(s => s.Id)
            .Select(s => new SolicitudTalentoAdminDto(
                s.Id,
                CodigoTalento.Formatear(s.PerfilLaboralId),
                s.Empresa.RazonSocial,
                s.Estado,
                s.FechaSolicitudUtc))
            .ToListAsync(ct);

    public async Task<Resultado<TalentoDto>> ObtenerCvCiegoAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default)
    {
        var membresia = await _db.UsuariosEmpresa.AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId && m.Usuario.Activo
                && m.Empresa.EstadoValidacion == EstadosValidacion.Aprobada)
            .Select(m => new
            {
                m.EmpresaId,
                ConsentimientoVigente = _db.Consentimientos
                    .Where(c => c.UsuarioId == usuarioId && c.Tipo == TiposConsentimiento.DatosPersonales)
                    .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                    .Select(c => c.Aceptado).FirstOrDefault(),
            })
            .SingleOrDefaultAsync(ct);
        if (membresia is null)
            return Resultado<TalentoDto>.Prohibido(
                "Tu empresa aún no ha sido aprobada por la OMIL.");
        if (!membresia.ConsentimientoVigente)
            return Resultado<TalentoDto>.Prohibido(
                "Tu cuenta no tiene consentimiento vigente para acceder al CV ciego.");

        var solicitud = await _db.SolicitudesTalento.AsNoTracking()
            .Where(s => s.Id == solicitudId && s.EmpresaId == membresia.EmpresaId)
            .Select(s => new
            {
                s.Estado,
                s.ProcesoActivo,
                s.PerfilLaboral.UsuarioId,
                s.PerfilLaboralId,
                s.PerfilLaboral.Usuario.Activo,
                s.PerfilLaboral.Usuario.TipoUsuario,
                s.PerfilLaboral.Usuario.EstadoValidacion,
            })
            .SingleOrDefaultAsync(ct);
        if (solicitud is null)
            return Resultado<TalentoDto>.NoEncontrado(
                "No existe una solicitud de talento de esta empresa con ese id.");
        if (!solicitud.ProcesoActivo || solicitud.Estado != EstadosSolicitudTalento.Autorizada)
            return Resultado<TalentoDto>.Prohibido(
                "La OMIL aún no ha autorizado la entrega del CV ciego para esta solicitud.");
        if (!solicitud.Activo || solicitud.TipoUsuario != Roles.Vecino
            || solicitud.EstadoValidacion != EstadosValidacion.Aprobada)
            return Resultado<TalentoDto>.Prohibido(
                "El perfil ya no está habilitado para compartir información.");

        var consentimientoVigente = await _db.Consentimientos.AsNoTracking()
            .Where(c => c.UsuarioId == solicitud.UsuarioId && c.Tipo == TiposConsentimiento.DatosPersonales)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .Select(c => (bool?)c.Aceptado)
            .FirstOrDefaultAsync(ct);
        if (consentimientoVigente != true)
            return Resultado<TalentoDto>.Prohibido(
                "El vecino ya no tiene consentimiento vigente para mostrar el CV ciego.");

        var cvCiego = await _db.Vitrina.AsNoTracking()
            .SingleOrDefaultAsync(t => t.CodigoTalento == CodigoTalento.Formatear(solicitud.PerfilLaboralId), ct);
        if (cvCiego is null)
            return Resultado<TalentoDto>.Prohibido(
                "El perfil ya no está habilitado para mostrar información.");

        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = usuarioId,
            ActorRol = Roles.Empresa,
            Accion = "EntregaCvCiego",
            Recurso = "SolicitudTalento",
            RecursoId = solicitudId.ToString(),
            Finalidad = "IntermediacionOMIL",
            FechaUtc = _reloj.GetUtcNow().UtcDateTime,
        });
        await _db.SaveChangesAsync(ct);

        return Resultado<TalentoDto>.Ok(TalentoVitrinaMapper.ADto(cvCiego));
    }
}
