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

        var usaCodigosLegacy = dto.CodigosTalento is not null;
        var usaSolicitudesDetalladas = dto.Solicitudes is not null;
        if (usaCodigosLegacy == usaSolicitudesDetalladas)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.CodigosTalento), "Envía una lista de códigos o una lista de solicitudes, no ambas.");

        if (usaSolicitudesDetalladas
            && (dto.Solicitudes!.Count is < 1 or > MaximoCodigos || dto.Solicitudes.Any(s => s is null)))
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.Solicitudes), "Incluye entre 1 y 50 solicitudes válidas.");

        var entradas = usaSolicitudesDetalladas
            ? dto.Solicitudes!.Select(s => (s.CodigoTalento, s.CargoReferencia, s.MensajeEmpresa)).ToList()
            : dto.CodigosTalento!.Select(c => (CodigoTalento: c, CargoReferencia: (string?)null, MensajeEmpresa: (string?)null)).ToList();
        if (entradas.Count is < 1 or > MaximoCodigos || entradas.Any(e => string.IsNullOrWhiteSpace(e.CodigoTalento)))
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.CodigosTalento), "Incluye entre 1 y 50 códigos de talento válidos.");

        entradas = entradas.Select(e => (
            CodigoTalento: e.CodigoTalento.Trim(),
            CargoReferencia: TextoOpcional(e.CargoReferencia),
            MensajeEmpresa: TextoOpcional(e.MensajeEmpresa))).ToList();
        var codigos = entradas.Select(e => e.CodigoTalento).ToList();
        if (codigos.Distinct(StringComparer.Ordinal).Count() != codigos.Count)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.CodigosTalento), "No repitas códigos de talento en la misma solicitud.");

        var perfiles = new List<(string Codigo, int PerfilId, string? CargoReferencia, string? MensajeEmpresa)>(codigos.Count);
        foreach (var entrada in entradas)
        {
            if (!CodigoTalento.TryParse(entrada.CodigoTalento, out var perfilId))
                return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                    nameof(dto.CodigosTalento), "Incluye entre 1 y 50 códigos de talento válidos.");
            perfiles.Add((entrada.CodigoTalento, perfilId, entrada.CargoReferencia, entrada.MensajeEmpresa));
        }

        var disponibles = await _db.Vitrina.AsNoTracking()
            .Where(t => codigos.Contains(t.CodigoTalento))
            .Select(t => t.CodigoTalento)
            .ToListAsync(ct);
        if (disponibles.Count != codigos.Count)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.CodigosTalento), "Uno o más talentos ya no están disponibles en la vitrina.");

        var perfilIds = perfiles.Select(p => p.PerfilId).ToList();
        var usuarioPorPerfil = await _db.PerfilesLaborales.AsNoTracking()
            .Where(p => perfilIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, p => p.UsuarioId, ct);
        if (usuarioPorPerfil.Count != perfilIds.Count)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Conflicto(
                "Uno o más perfiles ya no están disponibles para la intermediación.");

        var yaSolicitados = await _db.SolicitudesTalento.AsNoTracking()
            .AnyAsync(s => s.EmpresaId == empresa.EmpresaId
                && s.ProcesoActivo
                && perfilIds.Contains(s.PerfilLaboralId), ct);
        if (yaSolicitados)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Conflicto(
                "Ya existe una solicitud activa para uno o más talentos seleccionados.");

        var ahora = _reloj.GetUtcNow();
        var solicitudes = perfiles.Select(p => new SolicitudTalento
        {
            EmpresaId = empresa.EmpresaId,
            PerfilLaboralId = p.PerfilId,
            CargoReferencia = p.CargoReferencia,
            MensajeEmpresa = p.MensajeEmpresa,
            Estado = EstadosSolicitudTalento.NuevaSolicitud,
            ProcesoActivo = true,
            FechaSolicitudUtc = ahora,
            FechaUltimaActualizacionUtc = ahora,
        }).ToList();

        _db.SolicitudesTalento.AddRange(solicitudes);
        foreach (var solicitud in solicitudes)
        {
            _db.BitacoraIntermediacion.Add(new BitacoraIntermediacion
            {
                Solicitud = solicitud,
                ActorUsuarioId = usuarioId,
                ActorRol = Roles.Empresa,
                TipoAccion = TiposAccionIntermediacion.Creacion,
                EstadoNuevo = EstadosSolicitudTalento.NuevaSolicitud,
                Observacion = "Solicitud ingresada por la empresa para intermediación OMIL.",
                FechaRegistro = ahora,
            });
            _db.NotificacionesIntermediacion.Add(new NotificacionIntermediacion
            {
                Solicitud = solicitud,
                UsuarioId = usuarioPorPerfil[solicitud.PerfilLaboralId],
                Tipo = TiposNotificacionIntermediacion.NuevaSolicitud,
                Titulo = "Solicitud recibida por la OMIL",
                Mensaje = "Una empresa solicitó que la OMIL gestione una intermediación asociada a tu CV ciego.",
                FechaUtc = ahora,
            });
        }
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
            s.FechaSolicitudUtc,
            s.CargoReferencia,
            s.FechaUltimaActualizacionUtc)).ToList();

        _logger.LogInformation(
            "Usuario {UsuarioId} registró {Cantidad} solicitudes de talento para la empresa {EmpresaId}",
            usuarioId, respuesta.Count, empresa.EmpresaId);

        return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Ok(respuesta);
    }

    public async Task<Resultado<SolicitudTalentoAutorizadaDto>> AutorizarAsync(
        int adminId, int solicitudId, CancellationToken ct = default)
    {
        var adminHabilitado = await _db.Usuarios.AnyAsync(u =>
            u.Id == adminId && u.TipoUsuario == Roles.AdminOmil && u.Activo, ct);
        if (!adminHabilitado)
            return Resultado<SolicitudTalentoAutorizadaDto>.Prohibido(
                "La cuenta OMIL no está habilitada.");

        var solicitud = await _db.SolicitudesTalento
            .Include(s => s.PerfilLaboral).ThenInclude(p => p.Usuario)
            .Include(s => s.Empresa)
            .SingleOrDefaultAsync(s => s.Id == solicitudId, ct);
        if (solicitud is null)
            return Resultado<SolicitudTalentoAutorizadaDto>.NoEncontrado(
                "No existe una solicitud de talento con ese id.");
        if (!solicitud.ProcesoActivo
            || solicitud.Estado is not (EstadosSolicitudTalento.NuevaSolicitud or EstadosSolicitudTalento.PendienteOmil))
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
        var estadoAnterior = solicitud.Estado;
        solicitud.Estado = EstadosSolicitudTalento.EnGestion;
        solicitud.IdEjecutivoOmilAsignado ??= adminId;
        solicitud.FechaAutorizacionUtc = ahora;
        solicitud.FechaUltimaActualizacionUtc = ahora;
        _db.BitacoraIntermediacion.Add(new BitacoraIntermediacion
        {
            IdSolicitud = solicitud.Id,
            ActorUsuarioId = adminId,
            ActorRol = Roles.AdminOmil,
            TipoAccion = TiposAccionIntermediacion.CambioEstado,
            EstadoAnterior = estadoAnterior,
            EstadoNuevo = EstadosSolicitudTalento.EnGestion,
            Observacion = "Solicitud incorporada a gestión OMIL mediante la ruta compatible.",
            FechaRegistro = ahora,
        });
        _db.NotificacionesIntermediacion.Add(new NotificacionIntermediacion
        {
            IdSolicitud = solicitud.Id,
            UsuarioId = solicitud.PerfilLaboral.UsuarioId,
            Tipo = TiposNotificacionIntermediacion.CambioEstado,
            Titulo = "Tu proceso está en gestión",
            Mensaje = "La OMIL comenzó a gestionar tu solicitud de intermediación.",
            FechaUtc = ahora,
        });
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
        await IntermediacionService.AvisarContactoPendienteAsync(_db, solicitud, ahora, ct);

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
            "Admin {AdminId} inició la gestión OMIL para la solicitud {SolicitudId}",
            adminId, solicitud.Id);
        return Resultado<SolicitudTalentoAutorizadaDto>.Ok(new SolicitudTalentoAutorizadaDto(
            solicitud.Id, codigo, solicitud.Estado, solicitud.ProcesoActivo, ahora));
    }

    public async Task<IReadOnlyList<SolicitudTalentoAdminDto>> ListarPendientesAsync(CancellationToken ct = default) =>
        await _db.SolicitudesTalento.AsNoTracking()
            .Where(s => s.ProcesoActivo
                && (s.Estado == EstadosSolicitudTalento.NuevaSolicitud
                    || s.Estado == EstadosSolicitudTalento.PendienteOmil))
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
        if (!solicitud.ProcesoActivo
            || (solicitud.Estado != EstadosSolicitudTalento.EnGestion
                && solicitud.Estado != EstadosSolicitudTalento.DerivadoEmpresa))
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

    private static string? TextoOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
