using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Validation;

namespace ProviEmplea.Services;

public sealed class IntermediacionService : IIntermediacionService
{
    /// <summary>Motivo de las solicitudes que se cierran solas cuando el talento queda colocado.</summary>
    public const string MotivoCierrePorColocacion = "Cerrada automáticamente: el talento fue colocado en otro proceso.";

    private readonly ApplicationDbContext _db;
    private readonly ISolicitudTalentoService _solicitudes;
    private readonly TimeProvider _reloj;
    private readonly ILogger<IntermediacionService> _logger;

    public IntermediacionService(
        ApplicationDbContext db,
        ISolicitudTalentoService solicitudes,
        TimeProvider reloj,
        ILogger<IntermediacionService> logger)
    {
        _db = db;
        _solicitudes = solicitudes;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<Resultado<IReadOnlyList<IntermediacionEmpresaDto>>> CrearEmpresaAsync(
        int usuarioId, CrearIntermediacionesEmpresaDto dto, CancellationToken ct = default)
    {
        if (dto.Solicitudes is null || dto.Solicitudes.Count is < 1 or > 50
            || dto.Solicitudes.Any(s => s is null))
            return Resultado<IReadOnlyList<IntermediacionEmpresaDto>>.Invalido(
                nameof(dto.Solicitudes), "Incluye entre 1 y 50 solicitudes válidas.");

        var resultado = await _solicitudes.CrearAsync(usuarioId, new CrearSolicitudesTalentoDto
        {
            Solicitudes = dto.Solicitudes,
        }, ct);
        if (!resultado.Exito)
            return new Resultado<IReadOnlyList<IntermediacionEmpresaDto>>(
                default, resultado.Error, resultado.Campo, resultado.Mensaje);

        var respuesta = resultado.Valor!.Select(s => new IntermediacionEmpresaDto(
            s.Id,
            s.CodigoTalento,
            s.CargoReferencia,
            s.Estado,
            s.FechaSolicitudUtc,
            s.FechaUltimaActualizacionUtc)).ToArray();
        return Resultado<IReadOnlyList<IntermediacionEmpresaDto>>.Ok(respuesta);
    }

    public async Task<Resultado<PaginaDto<IntermediacionEmpresaDto>>> ListarEmpresaAsync(
        int usuarioId, int pagina, int tamanoPagina, CancellationToken ct = default)
    {
        var empresaId = await EmpresaAprobadaIdAsync(usuarioId, ct);
        if (empresaId is null)
            return Resultado<PaginaDto<IntermediacionEmpresaDto>>.Prohibido(MensajeEmpresaNoAprobada);

        var consulta = _db.SolicitudesTalento.AsNoTracking()
            .Where(s => s.EmpresaId == empresaId.Value);
        var conContacto = ConContactoVigente();
        var total = await consulta.CountAsync(ct);
        var filas = await consulta
            .OrderByDescending(s => s.FechaSolicitudUtc).ThenByDescending(s => s.Id)
            .Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina)
            .Select(s => new IntermediacionEmpresaDto(
                s.Id,
                CodigoTalento.Formatear(s.PerfilLaboralId),
                s.CargoReferencia,
                s.Estado,
                s.FechaSolicitudUtc,
                s.FechaUltimaActualizacionUtc,
                s.EtapaEmpresa,
                s.Mensajes.Count(m => m.RolRemitente == Roles.AdminOmil && m.LeidoUtc == null),
                conContacto.Any(c => c.Id == s.Id)))
            .ToListAsync(ct);
        return Resultado<PaginaDto<IntermediacionEmpresaDto>>.Ok(
            Paginar(filas, total, pagina, tamanoPagina));
    }

    public async Task<Resultado<IntermediacionEmpresaDto>> CambiarEtapaEmpresaAsync(
        int usuarioId, int solicitudId, CambiarEtapaEmpresaDto dto, CancellationToken ct = default)
    {
        var empresaId = await EmpresaAprobadaIdAsync(usuarioId, ct);
        if (empresaId is null) return Resultado<IntermediacionEmpresaDto>.Prohibido(MensajeEmpresaNoAprobada);

        var solicitud = await _db.SolicitudesTalento.Include(s => s.PerfilLaboral)
            .SingleOrDefaultAsync(s => s.Id == solicitudId && s.EmpresaId == empresaId, ct);
        if (solicitud is null) return Resultado<IntermediacionEmpresaDto>.NoEncontrado(MensajeSolicitudAjena);
        if (solicitud.Estado != EstadosSolicitudTalento.DerivadoEmpresa || !solicitud.ProcesoActivo)
            return Resultado<IntermediacionEmpresaDto>.Conflicto(
                "Solo puedes registrar avances en casos que la OMIL te derivó y siguen abiertos.");

        var ahora = _reloj.GetUtcNow();
        if (dto.Etapa == CambiarEtapaEmpresaDto.NoSeleccionado)
            RegistrarTransicion(solicitud, EstadosSolicitudTalento.CerradoSinColocacion, dto.MotivoCierre,
                "La empresa descartó al talento.", usuarioId, Roles.Empresa, ahora);
        else if (solicitud.EtapaEmpresa != dto.Etapa)
        {
            // Sin orden forzado: la empresa puede corregir una etapa (p. ej. volver a Contactado);
            // cada cambio queda en la bitácora.
            // Sin EstadoNuevo: la bitácora la ve la OMIL, pero no entra en la línea de tiempo del vecino.
            _db.BitacoraIntermediacion.Add(new BitacoraIntermediacion
            {
                IdSolicitud = solicitud.Id,
                ActorUsuarioId = usuarioId,
                ActorRol = Roles.Empresa,
                TipoAccion = TiposAccionIntermediacion.CambioEstado,
                Observacion = $"Etapa de la empresa: {dto.Etapa}.",
                FechaRegistro = ahora,
            });
            solicitud.EtapaEmpresa = dto.Etapa;
            solicitud.FechaUltimaActualizacionUtc = ahora;
            AgregarAuditoria(usuarioId, Roles.Empresa, solicitud.Id, "CambioEtapaEmpresa", ahora);
        }

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Cambio concurrente de etapa para solicitud {SolicitudId}", solicitudId);
            return Resultado<IntermediacionEmpresaDto>.Conflicto(
                "La OMIL actualizó este caso mientras lo editabas. Recarga e inténtalo nuevamente.");
        }
        return Resultado<IntermediacionEmpresaDto>.Ok(new IntermediacionEmpresaDto(
            solicitud.Id, CodigoTalento.Formatear(solicitud.PerfilLaboralId), solicitud.CargoReferencia,
            solicitud.Estado, solicitud.FechaSolicitudUtc, solicitud.FechaUltimaActualizacionUtc, solicitud.EtapaEmpresa,
            await _db.MensajesIntermediacion.CountAsync(m => m.IdSolicitud == solicitud.Id
                && m.RolRemitente == Roles.AdminOmil && m.LeidoUtc == null, ct),
            await ConContactoVigente().AnyAsync(s => s.Id == solicitud.Id, ct)));
    }

    public async Task<Resultado<ContactoTalentoDto>> ObtenerContactoEmpresaAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default)
    {
        var empresaId = await EmpresaAprobadaIdAsync(usuarioId, ct);
        if (empresaId is null) return Resultado<ContactoTalentoDto>.Prohibido(MensajeEmpresaNoAprobada);
        if (!await _db.SolicitudesTalento.AnyAsync(s => s.Id == solicitudId && s.EmpresaId == empresaId, ct))
            return Resultado<ContactoTalentoDto>.NoEncontrado(MensajeSolicitudAjena);

        var contacto = await ConContactoVigente()
            .Where(s => s.Id == solicitudId && s.EmpresaId == empresaId)
            .Select(s => new ContactoTalentoDto(
                s.PerfilLaboral.Usuario.NombreCompleto,
                s.PerfilLaboral.Usuario.Email,
                s.PerfilLaboral.Usuario.Telefono))
            .SingleOrDefaultAsync(ct);
        if (contacto is null)
            return Resultado<ContactoTalentoDto>.Prohibido(
                "Los datos de contacto no están disponibles: la OMIL no los compartió, el caso terminó o el talento retiró su autorización.");

        // Si no se puede registrar la consulta, tampoco se entregan los datos.
        AgregarAuditoria(usuarioId, Roles.Empresa, solicitudId, "ConsultaContactoTalento", _reloj.GetUtcNow());
        await _db.SaveChangesAsync(ct);
        return Resultado<ContactoTalentoDto>.Ok(contacto);
    }

    /// <summary>
    /// Única regla que decide si una empresa puede ver el contacto: la OMIL lo compartió, el caso sigue
    /// derivado y el talento mantiene su cuenta y sus dos autorizaciones. Se evalúa en cada lectura.
    /// </summary>
    private IQueryable<SolicitudTalento> ConContactoVigente() =>
        _db.SolicitudesTalento.AsNoTracking().Where(s =>
            s.ContactoCompartidoUtc != null
            && s.ProcesoActivo
            && s.Estado == EstadosSolicitudTalento.DerivadoEmpresa
            && s.PerfilLaboral.Usuario.Activo
            && s.PerfilLaboral.Usuario.EstadoValidacion == EstadosValidacion.Aprobada
            && _db.Consentimientos
                .Where(c => c.UsuarioId == s.PerfilLaboral.UsuarioId && c.Tipo == TiposConsentimiento.DatosPersonales)
                .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                .Select(c => (bool?)c.Aceptado).FirstOrDefault() == true
            && _db.Consentimientos
                .Where(c => c.UsuarioId == s.PerfilLaboral.UsuarioId && c.Tipo == TiposConsentimiento.ContactoEmpresas)
                .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                .Select(c => (bool?)c.Aceptado).FirstOrDefault() == true);

    private async Task<bool> AutorizaAsync(int vecinoId, string tipo, CancellationToken ct) =>
        await _db.Consentimientos.AsNoTracking()
            .Where(c => c.UsuarioId == vecinoId && c.Tipo == tipo)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .Select(c => (bool?)c.Aceptado).FirstOrDefaultAsync(ct) == true;

    // Las notas valen en cualquier caso propio (también antes de la derivación): son la memoria
    // interna de la empresa y no exponen datos del talento.
    public async Task<Resultado<IReadOnlyList<NotaInternaDto>>> ListarNotasEmpresaAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default)
    {
        var empresaId = await EmpresaAprobadaIdAsync(usuarioId, ct);
        if (empresaId is null) return Resultado<IReadOnlyList<NotaInternaDto>>.Prohibido(MensajeEmpresaNoAprobada);
        if (!await _db.SolicitudesTalento.AnyAsync(s => s.Id == solicitudId && s.EmpresaId == empresaId, ct))
            return Resultado<IReadOnlyList<NotaInternaDto>>.NoEncontrado(MensajeSolicitudAjena);

        var notas = await _db.NotasInternasEmpresa.AsNoTracking()
            .Where(n => n.IdSolicitud == solicitudId)
            .OrderByDescending(n => n.FechaUtc).ThenByDescending(n => n.Id)
            .Select(n => new NotaInternaDto(n.Id, n.Texto, n.Autor.NombreCompleto, n.FechaUtc))
            .ToListAsync(ct);
        return Resultado<IReadOnlyList<NotaInternaDto>>.Ok(notas);
    }

    public async Task<Resultado<NotaInternaDto>> AgregarNotaEmpresaAsync(
        int usuarioId, int solicitudId, CrearNotaInternaDto dto, CancellationToken ct = default)
    {
        var empresaId = await EmpresaAprobadaIdAsync(usuarioId, ct);
        if (empresaId is null) return Resultado<NotaInternaDto>.Prohibido(MensajeEmpresaNoAprobada);
        if (!await _db.SolicitudesTalento.AnyAsync(s => s.Id == solicitudId && s.EmpresaId == empresaId, ct))
            return Resultado<NotaInternaDto>.NoEncontrado(MensajeSolicitudAjena);

        var nota = new NotaInternaEmpresa
        {
            IdSolicitud = solicitudId,
            AutorUsuarioId = usuarioId,
            Texto = dto.Texto.Trim(),
            FechaUtc = _reloj.GetUtcNow(),
        };
        _db.NotasInternasEmpresa.Add(nota);
        await _db.SaveChangesAsync(ct);
        var autor = await _db.Usuarios.Where(u => u.Id == usuarioId).Select(u => u.NombreCompleto).SingleAsync(ct);
        return Resultado<NotaInternaDto>.Ok(new NotaInternaDto(nota.Id, nota.Texto, autor, nota.FechaUtc));
    }

    // ---------- Mensajes empresa <-> OMIL (T-05) ----------

    public async Task<Resultado<IReadOnlyList<MensajeIntermediacionDto>>> ListarMensajesEmpresaAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default)
    {
        var empresaId = await EmpresaAprobadaIdAsync(usuarioId, ct);
        if (empresaId is null) return Resultado<IReadOnlyList<MensajeIntermediacionDto>>.Prohibido(MensajeEmpresaNoAprobada);
        if (!await _db.SolicitudesTalento.AnyAsync(s => s.Id == solicitudId && s.EmpresaId == empresaId, ct))
            return Resultado<IReadOnlyList<MensajeIntermediacionDto>>.NoEncontrado(MensajeSolicitudAjena);
        return Resultado<IReadOnlyList<MensajeIntermediacionDto>>.Ok(await LeerConversacionAsync(solicitudId, Roles.Empresa, ct));
    }

    public async Task<Resultado<MensajeIntermediacionDto>> EnviarMensajeEmpresaAsync(
        int usuarioId, int solicitudId, EnviarMensajeIntermediacionDto dto, CancellationToken ct = default)
    {
        var empresaId = await EmpresaAprobadaIdAsync(usuarioId, ct);
        if (empresaId is null) return Resultado<MensajeIntermediacionDto>.Prohibido(MensajeEmpresaNoAprobada);
        var activo = await _db.SolicitudesTalento.Where(s => s.Id == solicitudId && s.EmpresaId == empresaId)
            .Select(s => (bool?)s.ProcesoActivo).SingleOrDefaultAsync(ct);
        if (activo is null) return Resultado<MensajeIntermediacionDto>.NoEncontrado(MensajeSolicitudAjena);
        if (activo == false) return Resultado<MensajeIntermediacionDto>.Conflicto(MensajeCasoCerrado);
        return Resultado<MensajeIntermediacionDto>.Ok(await GuardarMensajeAsync(solicitudId, usuarioId, Roles.Empresa, dto.Contenido, ct));
    }

    public async Task<Resultado<IReadOnlyList<MensajeIntermediacionDto>>> ListarMensajesOmilAsync(
        int adminId, int solicitudId, CancellationToken ct = default)
    {
        if (!await EsAdminActivoAsync(adminId, ct))
            return Resultado<IReadOnlyList<MensajeIntermediacionDto>>.Prohibido("La cuenta OMIL no está habilitada.");
        if (!await _db.SolicitudesTalento.AnyAsync(s => s.Id == solicitudId, ct))
            return Resultado<IReadOnlyList<MensajeIntermediacionDto>>.NoEncontrado("No existe una solicitud de intermediación con ese id.");
        return Resultado<IReadOnlyList<MensajeIntermediacionDto>>.Ok(await LeerConversacionAsync(solicitudId, Roles.AdminOmil, ct));
    }

    public async Task<Resultado<MensajeIntermediacionDto>> EnviarMensajeOmilAsync(
        int adminId, int solicitudId, EnviarMensajeIntermediacionDto dto, CancellationToken ct = default)
    {
        if (!await EsAdminActivoAsync(adminId, ct))
            return Resultado<MensajeIntermediacionDto>.Prohibido("La cuenta OMIL no está habilitada.");
        var caso = await _db.SolicitudesTalento.Where(s => s.Id == solicitudId)
            .Select(s => new { s.ProcesoActivo, s.PerfilLaboral.Usuario.NombreCompleto }).SingleOrDefaultAsync(ct);
        if (caso is null)
            return Resultado<MensajeIntermediacionDto>.NoEncontrado("No existe una solicitud de intermediación con ese id.");
        if (!caso.ProcesoActivo) return Resultado<MensajeIntermediacionDto>.Conflicto(MensajeCasoCerrado);
        // El contacto se entrega solo al derivar, con autorización y registro: nunca por mensajes.
        if (DetectorPii.Detectar(dto.Contenido, caso.NombreCompleto) is { } motivo)
            return Resultado<MensajeIntermediacionDto>.Invalido(nameof(dto.Contenido), motivo);
        return Resultado<MensajeIntermediacionDto>.Ok(await GuardarMensajeAsync(solicitudId, adminId, Roles.AdminOmil, dto.Contenido, ct));
    }

    /// <summary>Devuelve la conversación y marca como leídos los mensajes del otro rol.</summary>
    private async Task<IReadOnlyList<MensajeIntermediacionDto>> LeerConversacionAsync(
        int solicitudId, string lectorRol, CancellationToken ct)
    {
        var mensajes = await _db.MensajesIntermediacion
            .Where(m => m.IdSolicitud == solicitudId)
            .OrderBy(m => m.FechaEnvioUtc).ThenBy(m => m.Id)
            .ToListAsync(ct);
        var ahora = _reloj.GetUtcNow();
        var nuevos = mensajes.Where(m => m.RolRemitente != lectorRol && m.LeidoUtc is null).ToList();
        nuevos.ForEach(m => m.LeidoUtc = ahora);
        if (nuevos.Count > 0) await _db.SaveChangesAsync(ct);
        return mensajes.Select(AMensajeDto).ToArray();
    }

    private async Task<MensajeIntermediacionDto> GuardarMensajeAsync(
        int solicitudId, int remitenteId, string rol, string contenido, CancellationToken ct)
    {
        var mensaje = new MensajeIntermediacion
        {
            IdSolicitud = solicitudId,
            RemitenteUsuarioId = remitenteId,
            RolRemitente = rol,
            Contenido = contenido.Trim(),
            FechaEnvioUtc = _reloj.GetUtcNow(),
        };
        _db.MensajesIntermediacion.Add(mensaje);
        await _db.SaveChangesAsync(ct);
        return AMensajeDto(mensaje);
    }

    private static MensajeIntermediacionDto AMensajeDto(MensajeIntermediacion m) =>
        new(m.Id, m.RolRemitente, m.Contenido, m.FechaEnvioUtc, m.LeidoUtc);

    private const string MensajeCasoCerrado = "El caso ya terminó y no admite mensajes nuevos.";
    private const string MensajeEmpresaNoAprobada = "Tu empresa aún no ha sido aprobada por la OMIL.";
    private const string MensajeSolicitudAjena = "No existe una solicitud de tu empresa con ese id.";

    /// <summary>Empresa del usuario si este está activo y la empresa fue aprobada por la OMIL.</summary>
    private Task<int?> EmpresaAprobadaIdAsync(int usuarioId, CancellationToken ct) =>
        _db.UsuariosEmpresa.AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId && m.Usuario.Activo
                && m.Empresa.EstadoValidacion == EstadosValidacion.Aprobada)
            .Select(m => (int?)m.EmpresaId)
            .SingleOrDefaultAsync(ct);

    public async Task<Resultado<PaginaDto<IntermediacionTalentoResumenDto>>> ListarTalentoAsync(
        int usuarioId, int pagina, int tamanoPagina, CancellationToken ct = default)
    {
        if (!await EsVecinoActivoAsync(usuarioId, ct))
            return Resultado<PaginaDto<IntermediacionTalentoResumenDto>>.Prohibido(
                "La cuenta de talento no está habilitada.");

        var consulta = _db.SolicitudesTalento.AsNoTracking()
            .Where(s => s.PerfilLaboral.UsuarioId == usuarioId);
        var total = await consulta.CountAsync(ct);
        var filas = await consulta
            .OrderByDescending(s => s.FechaUltimaActualizacionUtc).ThenByDescending(s => s.Id)
            .Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina)
            .Select(s => new IntermediacionTalentoResumenDto(
                s.Id,
                CodigoTalento.Formatear(s.PerfilLaboralId),
                s.Empresa.RazonSocial,
                s.CargoReferencia,
                s.Estado,
                s.ProcesoActivo,
                s.FechaSolicitudUtc,
                s.FechaUltimaActualizacionUtc))
            .ToListAsync(ct);
        return Resultado<PaginaDto<IntermediacionTalentoResumenDto>>.Ok(
            Paginar(filas, total, pagina, tamanoPagina));
    }

    public async Task<Resultado<IntermediacionTalentoDetalleDto>> ObtenerTalentoAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default)
    {
        if (!await EsVecinoActivoAsync(usuarioId, ct))
            return Resultado<IntermediacionTalentoDetalleDto>.Prohibido(
                "La cuenta de talento no está habilitada.");

        var solicitud = await _db.SolicitudesTalento.AsNoTracking()
            .Where(s => s.Id == solicitudId && s.PerfilLaboral.UsuarioId == usuarioId)
            .Select(s => new
            {
                s.Id,
                s.PerfilLaboralId,
                s.Empresa.RazonSocial,
                s.CargoReferencia,
                s.Estado,
                s.ProcesoActivo,
                s.FechaSolicitudUtc,
                s.FechaUltimaActualizacionUtc,
            })
            .SingleOrDefaultAsync(ct);
        if (solicitud is null)
            return Resultado<IntermediacionTalentoDetalleDto>.NoEncontrado(
                "No existe un proceso asociado a tu perfil.");

        var bitacora = await _db.BitacoraIntermediacion.AsNoTracking()
            .Where(b => b.IdSolicitud == solicitudId
                && (b.TipoAccion == TiposAccionIntermediacion.Creacion
                    || b.EstadoNuevo != null
                    || b.ObservacionTalento != null))
            .OrderBy(b => b.FechaRegistro).ThenBy(b => b.Id)
            .Select(b => new
            {
                b.Id,
                b.TipoAccion,
                b.EstadoNuevo,
                b.ObservacionTalento,
                b.FechaRegistro,
            })
            .ToListAsync(ct);
        var timeline = bitacora
            .Select(b => CrearEventoTalento(
                b.Id, b.TipoAccion, b.EstadoNuevo, b.ObservacionTalento, b.FechaRegistro))
            .Where(evento => evento is not null)
            .Select(evento => evento!)
            .ToArray();

        return Resultado<IntermediacionTalentoDetalleDto>.Ok(new IntermediacionTalentoDetalleDto(
            solicitud.Id,
            CodigoTalento.Formatear(solicitud.PerfilLaboralId),
            solicitud.RazonSocial,
            solicitud.CargoReferencia,
            solicitud.Estado,
            solicitud.ProcesoActivo,
            solicitud.FechaSolicitudUtc,
            solicitud.FechaUltimaActualizacionUtc,
            timeline));
    }

    public async Task<Resultado<NotificacionesTalentoPaginaDto>> ListarNotificacionesTalentoAsync(
        int usuarioId, int pagina, int tamanoPagina, CancellationToken ct = default)
    {
        if (!await EsVecinoActivoAsync(usuarioId, ct))
            return Resultado<NotificacionesTalentoPaginaDto>.Prohibido(
                "La cuenta de talento no está habilitada.");

        var consulta = _db.NotificacionesIntermediacion.AsNoTracking()
            .Where(n => n.UsuarioId == usuarioId);
        var total = await consulta.CountAsync(ct);
        var noLeidas = await consulta.CountAsync(n => !n.Leida, ct);
        var filas = await consulta
            .OrderByDescending(n => n.FechaUtc).ThenByDescending(n => n.Id)
            .Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina)
            .Select(n => new NotificacionTalentoDto(
                n.Id,
                n.IdSolicitud,
                CodigoTalento.Formatear(n.Solicitud.PerfilLaboralId),
                n.Solicitud.Empresa.RazonSocial,
                n.Solicitud.CargoReferencia,
                n.Tipo,
                n.Titulo,
                n.Mensaje,
                n.FechaUtc,
                n.Leida,
                n.FechaLecturaUtc))
            .ToListAsync(ct);
        return Resultado<NotificacionesTalentoPaginaDto>.Ok(
            new NotificacionesTalentoPaginaDto(
                noLeidas, Paginar(filas, total, pagina, tamanoPagina)));
    }

    public async Task<Resultado<bool>> MarcarNotificacionTalentoLeidaAsync(
        int usuarioId, long notificacionId, CancellationToken ct = default)
    {
        if (!await EsVecinoActivoAsync(usuarioId, ct))
            return Resultado<bool>.Prohibido("La cuenta de talento no está habilitada.");

        var notificacion = await _db.NotificacionesIntermediacion
            .SingleOrDefaultAsync(n => n.Id == notificacionId && n.UsuarioId == usuarioId, ct);
        if (notificacion is null)
            return Resultado<bool>.NoEncontrado("No existe un aviso asociado a tu cuenta.");

        if (!notificacion.Leida)
        {
            notificacion.Leida = true;
            notificacion.FechaLecturaUtc = _reloj.GetUtcNow();
            await _db.SaveChangesAsync(ct);
        }

        return Resultado<bool>.Ok(true);
    }

    public async Task<IntermediacionOmilPaginaDto> ListarOmilAsync(
        string? estado, bool soloInclusionLey21015, string? busqueda, int? empresaId,
        int pagina, int tamanoPagina, CancellationToken ct = default)
    {
        var consulta = _db.SolicitudesTalento.AsNoTracking();
        // Por id, no por nombre: dos empresas con razón social parecida no se mezclan (T-08).
        if (empresaId is not null)
            consulta = consulta.Where(s => s.EmpresaId == empresaId);
        if (!string.IsNullOrWhiteSpace(estado))
            consulta = consulta.Where(s => s.Estado == estado);

        if (soloInclusionLey21015)
            consulta = consulta.Where(s => s.PerfilLaboral.DiscapacidadLey21015 == true
                && _db.Consentimientos
                    .Where(c => c.UsuarioId == s.PerfilLaboral.UsuarioId
                        && c.Tipo == TiposConsentimiento.InclusionLaboral)
                    .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                    .Select(c => (bool?)c.Aceptado).FirstOrDefault() == true);

        var termino = busqueda?.Trim();
        if (!string.IsNullOrEmpty(termino))
        {
            var codigoEspecifico = CodigoTalento.TryParse(termino, out var perfilId);
            consulta = consulta.Where(s =>
                (codigoEspecifico && s.PerfilLaboralId == perfilId)
                || s.CargoReferencia!.Contains(termino)
                || s.Empresa.RazonSocial.Contains(termino)
                || s.Empresa.RutEmpresa.Contains(termino)
                || s.PerfilLaboral.Usuario.NombreCompleto.Contains(termino)
                || s.PerfilLaboral.Usuario.Run.Contains(termino));
        }

        var total = await consulta.CountAsync(ct);
        var solicitudes = await consulta
            .OrderByDescending(s => s.FechaUltimaActualizacionUtc).ThenByDescending(s => s.Id)
            .Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina)
            .Select(s => new IntermediacionOmilResumenDto(
                s.Id,
                CodigoTalento.Formatear(s.PerfilLaboralId),
                s.Empresa.RazonSocial,
                s.CargoReferencia,
                s.Estado,
                _db.Consentimientos
                    .Where(c => c.UsuarioId == s.PerfilLaboral.UsuarioId
                        && c.Tipo == TiposConsentimiento.InclusionLaboral)
                    .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                    .Select(c => (bool?)c.Aceptado).FirstOrDefault() == true
                    ? s.PerfilLaboral.DiscapacidadLey21015 : null,
                s.FechaSolicitudUtc,
                s.FechaUltimaActualizacionUtc,
                s.EmpresaId,
                s.EtapaEmpresa,
                s.Mensajes.Count(m => m.RolRemitente == Roles.Empresa && m.LeidoUtc == null),
                // Distingue el descarte de la empresa del cierre que hace la OMIL (T-08).
                s.Bitacora.Any(b => b.ActorRol == Roles.Empresa
                    && b.EstadoNuevo == EstadosSolicitudTalento.CerradoSinColocacion)))
            .ToListAsync(ct);

        var ahora = _reloj.GetUtcNow();
        var inicioMes = new DateTimeOffset(ahora.Year, ahora.Month, 1, 0, 0, 0, TimeSpan.Zero);
        var todas = _db.SolicitudesTalento.AsNoTracking();
        var kpis = new IntermediacionKpisDto(
            await todas.CountAsync(s => s.Estado == EstadosSolicitudTalento.NuevaSolicitud, ct),
            await todas.CountAsync(s => s.Estado == EstadosSolicitudTalento.NuevaSolicitud
                && s.FechaSolicitudUtc <= ahora.AddHours(-48), ct),
            await todas.CountAsync(s => s.Estado == EstadosSolicitudTalento.EnGestion, ct),
            await todas.CountAsync(s => s.Estado == EstadosSolicitudTalento.DerivadoEmpresa, ct),
            await _db.BitacoraIntermediacion.AsNoTracking()
                .Where(b => b.EstadoNuevo == EstadosSolicitudTalento.Colocado && b.FechaRegistro >= inicioMes)
                .Select(b => b.IdSolicitud).Distinct().CountAsync(ct));

        return new IntermediacionOmilPaginaDto(
            Paginar(solicitudes, total, pagina, tamanoPagina), kpis);
    }

    public async Task<IReadOnlyList<EmpresaFiltroOmilDto>> ListarEmpresasConCasosAsync(CancellationToken ct = default) =>
        await _db.Empresas.AsNoTracking()
            .Where(e => e.SolicitudesTalento.Any())
            .OrderBy(e => e.RazonSocial).ThenBy(e => e.Id)
            .Select(e => new EmpresaFiltroOmilDto(e.Id, e.RazonSocial, e.RutEmpresa))
            .ToListAsync(ct);

    public async Task<Resultado<IntermediacionDetalleOmilDto>> ObtenerOmilAsync(
        int adminId, int solicitudId, CancellationToken ct = default)
    {
        if (!await EsAdminActivoAsync(adminId, ct))
            return Resultado<IntermediacionDetalleOmilDto>.Prohibido("La cuenta OMIL no está habilitada.");

        var solicitud = await _db.SolicitudesTalento
            .Include(s => s.PerfilLaboral).ThenInclude(p => p.Usuario)
            .Include(s => s.Empresa).ThenInclude(e => e.Usuario)
            .Include(s => s.Bitacora).ThenInclude(b => b.Actor)
            .Include(s => s.ContactoCompartidoPor)
            .SingleOrDefaultAsync(s => s.Id == solicitudId, ct);
        if (solicitud is null)
            return Resultado<IntermediacionDetalleOmilDto>.NoEncontrado(
                "No existe una solicitud de intermediación con ese id.");

        var talento = solicitud.PerfilLaboral.Usuario;
        if (talento.TipoUsuario != Roles.Vecino || !talento.Activo
            || talento.EstadoValidacion != EstadosValidacion.Aprobada)
            return Resultado<IntermediacionDetalleOmilDto>.Conflicto(
                "El talento ya no está habilitado para la gestión de intermediación.");

        if (!await AutorizaAsync(talento.Id, TiposConsentimiento.DatosPersonales, ct))
            return Resultado<IntermediacionDetalleOmilDto>.Prohibido(
                "El talento no tiene consentimiento vigente para el tratamiento de sus datos.");

        var codigo = CodigoTalento.Formatear(solicitud.PerfilLaboralId);
        var cvCiego = await _db.Vitrina.AsNoTracking()
            .SingleOrDefaultAsync(v => v.CodigoTalento == codigo, ct);
        // Un talento colocado sale de la vitrina (V21): en un proceso terminado el detalle se
        // entrega sin CV ciego para que la OMIL conserve la trazabilidad del caso.
        if (cvCiego is null && solicitud.ProcesoActivo)
            return Resultado<IntermediacionDetalleOmilDto>.Conflicto(
                "El CV ciego ya no está disponible para esta solicitud.");

        var fecha = _reloj.GetUtcNow();
        _db.AuditoriaAccesosPii.Add(new AuditoriaAccesoPii
        {
            IdUsuarioOmil = adminId,
            IdTalento = solicitud.PerfilLaboralId,
            IdSolicitud = solicitud.Id,
            FechaAcceso = fecha,
        });

        var detalle = new IntermediacionDetalleOmilDto(
            solicitud.Id,
            solicitud.Estado,
            solicitud.EtapaEmpresa,
            solicitud.CargoReferencia,
            solicitud.MensajeEmpresa,
            solicitud.MotivoCierre,
            solicitud.IdEjecutivoOmilAsignado,
            solicitud.FechaSolicitudUtc,
            solicitud.FechaUltimaActualizacionUtc,
            new TalentoIntermediacionPiiDto(
                talento.Id, talento.Run, talento.NombreCompleto, talento.Email, talento.Telefono),
            cvCiego is null ? null : TalentoVitrinaMapper.ADto(cvCiego),
            new EmpresaContactoIntermediacionDto(
                solicitud.Empresa.RutEmpresa,
                solicitud.Empresa.RazonSocial,
                solicitud.Empresa.Usuario.NombreCompleto,
                solicitud.Empresa.Usuario.Email!,   // solo los vecinos pueden no tener correo
                solicitud.Empresa.Usuario.Telefono),
            solicitud.Bitacora.OrderBy(b => b.FechaRegistro).ThenBy(b => b.Id)
                .Select(b => new BitacoraIntermediacionDto(
                    b.Id,
                    b.ActorUsuarioId,
                    b.Actor.NombreCompleto,
                    b.ActorRol,
                    b.TipoAccion,
                    b.EstadoAnterior,
                    b.EstadoNuevo,
                    b.Observacion,
                    b.ObservacionTalento,
                    b.FechaRegistro))
                .ToArray(),
            await AutorizaAsync(talento.Id, TiposConsentimiento.ContactoEmpresas, ct),
            solicitud.ContactoCompartidoUtc,
            solicitud.ContactoCompartidoPor?.NombreCompleto);

        await _db.SaveChangesAsync(ct);
        return Resultado<IntermediacionDetalleOmilDto>.Ok(detalle);
    }

    public async Task<Resultado<IntermediacionEstadoActualizadoDto>> CambiarEstadoAsync(
        int adminId, int solicitudId, CambiarEstadoIntermediacionDto dto, CancellationToken ct = default)
    {
        if (!await EsAdminActivoAsync(adminId, ct))
            return Resultado<IntermediacionEstadoActualizadoDto>.Prohibido("La cuenta OMIL no está habilitada.");

        var solicitud = await _db.SolicitudesTalento
            .Include(s => s.PerfilLaboral).ThenInclude(p => p.Usuario)
            .Include(s => s.Empresa)
            .SingleOrDefaultAsync(s => s.Id == solicitudId, ct);
        if (solicitud is null)
            return Resultado<IntermediacionEstadoActualizadoDto>.NoEncontrado(
                "No existe una solicitud de intermediación con ese id.");
        if (!solicitud.ProcesoActivo)
            return Resultado<IntermediacionEstadoActualizadoDto>.Conflicto(
                "El proceso ya está finalizado y no admite nuevas transiciones.");
        if (!TransicionPermitida(solicitud.Estado, dto.Estado))
            return Resultado<IntermediacionEstadoActualizadoDto>.Conflicto(
                "La transición de estado solicitada no está permitida.");
        // Regla de la OMIL (17/12): a la empresa no le sirve un caso sin contacto, así que derivar exige
        // la autorización del talento y entrega sus datos en el mismo paso.
        var derivando = dto.Estado == EstadosSolicitudTalento.DerivadoEmpresa;
        if (derivando
            && await MotivoContactoNoCompartibleAsync(solicitud.PerfilLaboral.Usuario, ct) is { } impedimento)
            return Resultado<IntermediacionEstadoActualizadoDto>.Conflicto(
                $"{impedimento} Sin el contacto no se puede derivar el caso.");

        var ahora = _reloj.GetUtcNow();
        if (dto.Estado == EstadosSolicitudTalento.Colocado)
        {
            if (solicitud.PerfilLaboral.FechaContratacionUtc is not null)
                return Resultado<IntermediacionEstadoActualizadoDto>.Conflicto(
                    "El talento ya figura como colocado en otro proceso.");

            // El perfil sale de la vitrina (vw_cv_ciego filtra FechaContratacionUtc) y las demás
            // solicitudes activas se cierran: el talento deja de estar disponible.
            solicitud.PerfilLaboral.FechaContratacionUtc = ahora;
            var otras = await _db.SolicitudesTalento
                .Include(s => s.PerfilLaboral)
                .Where(s => s.PerfilLaboralId == solicitud.PerfilLaboralId
                    && s.Id != solicitud.Id && s.ProcesoActivo)
                .ToListAsync(ct);
            foreach (var otra in otras)
            {
                _db.BitacoraIntermediacion.Add(new BitacoraIntermediacion
                {
                    IdSolicitud = otra.Id,
                    ActorUsuarioId = adminId,
                    ActorRol = Roles.AdminOmil,
                    TipoAccion = TiposAccionIntermediacion.Cierre,
                    EstadoAnterior = otra.Estado,
                    EstadoNuevo = EstadosSolicitudTalento.CerradoSinColocacion,
                    Observacion = MotivoCierrePorColocacion,
                    FechaRegistro = ahora,
                });
                otra.Estado = EstadosSolicitudTalento.CerradoSinColocacion;
                otra.MotivoCierre = MotivoCierrePorColocacion;
                otra.ProcesoActivo = false;
                otra.FechaUltimaActualizacionUtc = ahora;
            }
        }

        solicitud.IdEjecutivoOmilAsignado ??= adminId;
        RegistrarTransicion(solicitud, dto.Estado, dto.MotivoCierre, dto.Observacion, adminId, Roles.AdminOmil, ahora);
        if (derivando) CompartirContacto(solicitud, adminId, ahora);
        if (dto.Estado == EstadosSolicitudTalento.EnGestion)
            await AvisarContactoPendienteAsync(_db, solicitud, ahora, ct);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Cambio concurrente de estado para solicitud {SolicitudId}", solicitudId);
            return Resultado<IntermediacionEstadoActualizadoDto>.Conflicto(
                "La solicitud fue modificada por otro ejecutivo. Actualiza el estado e inténtalo nuevamente.");
        }

        return Resultado<IntermediacionEstadoActualizadoDto>.Ok(new IntermediacionEstadoActualizadoDto(
            solicitud.Id,
            solicitud.Estado,
            solicitud.IdEjecutivoOmilAsignado,
            solicitud.ProcesoActivo,
            solicitud.FechaUltimaActualizacionUtc));
    }

    public async Task<Resultado<IntermediacionEstadoActualizadoDto>> CompartirContactoAsync(
        int adminId, int solicitudId, CancellationToken ct = default)
    {
        if (!await EsAdminActivoAsync(adminId, ct))
            return Resultado<IntermediacionEstadoActualizadoDto>.Prohibido("La cuenta OMIL no está habilitada.");
        var solicitud = await _db.SolicitudesTalento
            .Include(s => s.PerfilLaboral).ThenInclude(p => p.Usuario)
            .Include(s => s.Empresa)
            .SingleOrDefaultAsync(s => s.Id == solicitudId, ct);
        if (solicitud is null)
            return Resultado<IntermediacionEstadoActualizadoDto>.NoEncontrado(
                "No existe una solicitud de intermediación con ese id.");
        if (!solicitud.ProcesoActivo || solicitud.Estado != EstadosSolicitudTalento.DerivadoEmpresa)
            return Resultado<IntermediacionEstadoActualizadoDto>.Conflicto(
                "El contacto solo se comparte en casos derivados a la empresa que sigan abiertos.");
        if (solicitud.ContactoCompartidoUtc is not null)
            return Resultado<IntermediacionEstadoActualizadoDto>.Conflicto("El contacto ya se compartió con la empresa.");
        if (await MotivoContactoNoCompartibleAsync(solicitud.PerfilLaboral.Usuario, ct) is { } impedimento)
            return Resultado<IntermediacionEstadoActualizadoDto>.Conflicto(impedimento);

        var ahora = _reloj.GetUtcNow();
        CompartirContacto(solicitud, adminId, ahora);
        solicitud.FechaUltimaActualizacionUtc = ahora;
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Cambio concurrente al compartir el contacto de la solicitud {SolicitudId}", solicitudId);
            return Resultado<IntermediacionEstadoActualizadoDto>.Conflicto(
                "La solicitud cambió mientras la editabas. Recarga el caso e inténtalo nuevamente.");
        }
        return Resultado<IntermediacionEstadoActualizadoDto>.Ok(new IntermediacionEstadoActualizadoDto(
            solicitud.Id, solicitud.Estado, solicitud.IdEjecutivoOmilAsignado, solicitud.ProcesoActivo,
            solicitud.FechaUltimaActualizacionUtc));
    }

    /// <summary>Por qué no se puede entregar el contacto del talento a una empresa; null si se puede.</summary>
    private async Task<string?> MotivoContactoNoCompartibleAsync(Usuario talento, CancellationToken ct)
    {
        if (!talento.Activo || talento.EstadoValidacion != EstadosValidacion.Aprobada
            || !await AutorizaAsync(talento.Id, TiposConsentimiento.DatosPersonales, ct)
            || !await AutorizaAsync(talento.Id, TiposConsentimiento.ContactoEmpresas, ct))
            return "El talento no autoriza compartir su contacto con empresas.";
        return talento.Email is null && talento.Telefono is null
            ? "El talento no tiene correo ni teléfono registrados: agrégalos en su ficha."
            : null;
    }

    public async Task<Resultado<BitacoraIntermediacionDto>> AgregarBitacoraAsync(
        int adminId, int solicitudId, AgregarBitacoraIntermediacionDto dto, CancellationToken ct = default)
    {
        if (!await EsAdminActivoAsync(adminId, ct))
            return Resultado<BitacoraIntermediacionDto>.Prohibido("La cuenta OMIL no está habilitada.");

        var solicitud = await _db.SolicitudesTalento
            .Include(s => s.PerfilLaboral)
            .SingleOrDefaultAsync(s => s.Id == solicitudId, ct);
        if (solicitud is null)
            return Resultado<BitacoraIntermediacionDto>.NoEncontrado(
                "No existe una solicitud de intermediación con ese id.");
        if (!solicitud.ProcesoActivo)
            return Resultado<BitacoraIntermediacionDto>.Conflicto(
                "No se pueden agregar notas a un proceso finalizado.");

        var actor = await _db.Usuarios.AsNoTracking()
            .Where(u => u.Id == adminId)
            .Select(u => u.NombreCompleto)
            .SingleAsync(ct);
        var ahora = _reloj.GetUtcNow();
        var entrada = new BitacoraIntermediacion
        {
            IdSolicitud = solicitud.Id,
            ActorUsuarioId = adminId,
            ActorRol = Roles.AdminOmil,
            TipoAccion = dto.TipoAccion,
            Observacion = dto.Observacion.Trim(),
            ObservacionTalento = TextoOpcional(dto.MensajeTalento),
            FechaRegistro = ahora,
        };
        solicitud.FechaUltimaActualizacionUtc = ahora;
        _db.BitacoraIntermediacion.Add(entrada);
        if (entrada.ObservacionTalento is not null)
        {
            _db.NotificacionesIntermediacion.Add(new NotificacionIntermediacion
            {
                IdSolicitud = solicitud.Id,
                UsuarioId = solicitud.PerfilLaboral.UsuarioId,
                Tipo = TiposNotificacionIntermediacion.ActualizacionOmil,
                Titulo = "Actualización de tu proceso",
                Mensaje = entrada.ObservacionTalento,
                FechaUtc = ahora,
            });
        }
        AgregarAuditoria(adminId, Roles.AdminOmil, solicitud.Id, "NotaIntermediacion", ahora);
        await _db.SaveChangesAsync(ct);

        return Resultado<BitacoraIntermediacionDto>.Ok(new BitacoraIntermediacionDto(
            entrada.Id,
            adminId,
            actor,
            Roles.AdminOmil,
            entrada.TipoAccion,
            null,
            null,
            entrada.Observacion,
            entrada.ObservacionTalento,
            entrada.FechaRegistro));
    }

    private Task<bool> EsVecinoActivoAsync(int usuarioId, CancellationToken ct) =>
        _db.Usuarios.AnyAsync(u => u.Id == usuarioId && u.Activo && u.TipoUsuario == Roles.Vecino, ct);

    private static string? TextoOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static NotificacionIntermediacion? CrearNotificacionEstado(
        SolicitudTalento solicitud, DateTimeOffset fecha)
    {
        var (titulo, mensaje) = solicitud.Estado switch
        {
            EstadosSolicitudTalento.EnGestion =>
                ("Tu proceso está en gestión", "La OMIL comenzó a gestionar tu solicitud de intermediación."),
            EstadosSolicitudTalento.DerivadoEmpresa =>
                ("Proceso derivado a empresa", "La OMIL derivó el proceso a la empresa solicitante."),
            EstadosSolicitudTalento.Colocado =>
                ("Colocación registrada", "La OMIL registró una colocación en este proceso."),
            EstadosSolicitudTalento.CerradoSinColocacion =>
                ("Proceso finalizado", "El proceso finalizó sin colocación."),
            _ => (null, null),
        };
        if (titulo is null || mensaje is null) return null;

        return new NotificacionIntermediacion
        {
            IdSolicitud = solicitud.Id,
            UsuarioId = solicitud.PerfilLaboral.UsuarioId,
            Tipo = TiposNotificacionIntermediacion.CambioEstado,
            Titulo = titulo,
            Mensaje = mensaje,
            FechaUtc = fecha,
        };
    }

    private static IntermediacionTalentoEventoDto? CrearEventoTalento(
        long id, string tipoAccion, string? estado, string? mensajeTalento, DateTimeOffset fecha)
    {
        if (!string.IsNullOrWhiteSpace(mensajeTalento))
            return new IntermediacionTalentoEventoDto(
                id, "ActualizacionOMIL", "Actualización de la OMIL", mensajeTalento, fecha);

        if (tipoAccion == TiposAccionIntermediacion.Creacion)
            return new IntermediacionTalentoEventoDto(
                id, TiposNotificacionIntermediacion.NuevaSolicitud,
                "Solicitud recibida", "La OMIL recibió una solicitud para gestionar tu perfil.", fecha);

        var (titulo, mensaje) = estado switch
        {
            EstadosSolicitudTalento.NuevaSolicitud =>
                ("Solicitud recibida", "La OMIL recibió una solicitud para gestionar tu perfil."),
            EstadosSolicitudTalento.EnGestion =>
                ("Tu proceso está en gestión", "La OMIL comenzó a gestionar tu solicitud de intermediación."),
            EstadosSolicitudTalento.DerivadoEmpresa =>
                ("Proceso derivado a empresa", "La OMIL derivó el proceso a la empresa solicitante."),
            EstadosSolicitudTalento.Colocado =>
                ("Colocación registrada", "La OMIL registró una colocación en este proceso."),
            EstadosSolicitudTalento.CerradoSinColocacion =>
                ("Proceso finalizado", "El proceso finalizó sin colocación."),
            _ => (null, null),
        };
        return titulo is null || mensaje is null
            ? null
            : new IntermediacionTalentoEventoDto(
                id, TiposNotificacionIntermediacion.CambioEstado, titulo, mensaje, fecha);
    }

    private Task<bool> EsAdminActivoAsync(int adminId, CancellationToken ct) =>
        _db.Usuarios.AnyAsync(u => u.Id == adminId && u.Activo && u.TipoUsuario == Roles.AdminOmil, ct);

    /// <summary>
    /// Aplica un cambio de estado con todo lo que exige: cierre coherente con ProcesoActivo y motivo,
    /// bitácora, aviso al vecino y auditoría. Lo usan la OMIL y la empresa (al descartar).
    /// </summary>
    private void RegistrarTransicion(SolicitudTalento solicitud, string estado, string? motivoCierre,
        string observacion, int actorId, string actorRol, DateTimeOffset ahora)
    {
        var anterior = solicitud.Estado;
        solicitud.Estado = estado;
        solicitud.FechaUltimaActualizacionUtc = ahora;
        solicitud.MotivoCierre = estado == EstadosSolicitudTalento.CerradoSinColocacion
            ? motivoCierre!.Trim()
            : null;
        solicitud.ProcesoActivo = estado is not (
            EstadosSolicitudTalento.Colocado or EstadosSolicitudTalento.CerradoSinColocacion);
        if (anterior == EstadosSolicitudTalento.NuevaSolicitud
            && estado == EstadosSolicitudTalento.EnGestion)
            solicitud.FechaAutorizacionUtc = ahora;

        var tipoAccion = estado switch
        {
            EstadosSolicitudTalento.DerivadoEmpresa => TiposAccionIntermediacion.Derivacion,
            EstadosSolicitudTalento.CerradoSinColocacion => TiposAccionIntermediacion.Cierre,
            _ => TiposAccionIntermediacion.CambioEstado,
        };
        _db.BitacoraIntermediacion.Add(new BitacoraIntermediacion
        {
            IdSolicitud = solicitud.Id,
            ActorUsuarioId = actorId,
            ActorRol = actorRol,
            TipoAccion = tipoAccion,
            EstadoAnterior = anterior,
            EstadoNuevo = solicitud.Estado,
            Observacion = observacion.Trim(),
            FechaRegistro = ahora,
        });
        var notificacion = CrearNotificacionEstado(solicitud, ahora);
        if (notificacion is not null)
            _db.NotificacionesIntermediacion.Add(notificacion);
        AgregarAuditoria(actorId, actorRol, solicitud.Id, "CambioEstadoIntermediacion", ahora);
    }

    /// <summary>
    /// Al pasar a En gestión, si el talento no autorizó compartir su contacto, le avisa que una empresa
    /// está interesada y que el proceso no avanza sin esa autorización. Quien no tiene clave propia no
    /// ve avisos: la OMIL registra su autorización firmada en la ficha. Requiere Usuario y Empresa cargados.
    /// </summary>
    internal static async Task AvisarContactoPendienteAsync(
        ApplicationDbContext db, SolicitudTalento solicitud, DateTimeOffset ahora, CancellationToken ct)
    {
        var talento = solicitud.PerfilLaboral.Usuario;
        if (AccesosCuenta.De(talento) == AccesosCuenta.SinAcceso) return;
        var autoriza = await db.Consentimientos.AsNoTracking()
            .Where(c => c.UsuarioId == talento.Id && c.Tipo == TiposConsentimiento.ContactoEmpresas)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .Select(c => (bool?)c.Aceptado).FirstOrDefaultAsync(ct) == true;
        if (autoriza) return;

        db.NotificacionesIntermediacion.Add(new NotificacionIntermediacion
        {
            IdSolicitud = solicitud.Id,
            UsuarioId = talento.Id,
            Tipo = TiposNotificacionIntermediacion.ActualizacionOmil,
            Titulo = TituloAvisoContactoPendiente,
            Mensaje = $"{solicitud.Empresa.RazonSocial} está interesada en tu perfil y necesita tus datos de contacto "
                + "para avanzar en el proceso de selección. Mientras no autorices compartirlos, el proceso no puede "
                + "avanzar. Puedes hacerlo en Privacidad y mis datos.",
            FechaUtc = ahora,
        });
    }

    internal const string TituloAvisoContactoPendiente = "Una empresa está interesada en tu perfil";

    /// <summary>Deja constancia de la entrega y avisa al talento qué empresa recibió sus datos.</summary>
    private void CompartirContacto(SolicitudTalento solicitud, int adminId, DateTimeOffset ahora)
    {
        var talento = solicitud.PerfilLaboral.Usuario;
        var datos = (talento.Email, talento.Telefono) switch
        {
            (not null, not null) => "tu nombre, correo y teléfono",
            (not null, null) => "tu nombre y correo",
            _ => "tu nombre y teléfono",
        };
        var aviso = $"La OMIL compartió {datos} con {solicitud.Empresa.RazonSocial} para que pueda contactarte. "
            + "Puedes retirar esta autorización en Privacidad y mis datos.";

        solicitud.ContactoCompartidoUtc = ahora;
        solicitud.ContactoCompartidoPorId = adminId;
        // La bitácora no se puede corregir ni borrar: nunca lleva los datos, solo el hecho.
        _db.BitacoraIntermediacion.Add(new BitacoraIntermediacion
        {
            IdSolicitud = solicitud.Id,
            ActorUsuarioId = adminId,
            ActorRol = Roles.AdminOmil,
            TipoAccion = TiposAccionIntermediacion.Otro,
            Observacion = "Se compartieron los datos de contacto del talento con la empresa.",
            ObservacionTalento = aviso,
            FechaRegistro = ahora,
        });
        _db.NotificacionesIntermediacion.Add(new NotificacionIntermediacion
        {
            IdSolicitud = solicitud.Id,
            UsuarioId = talento.Id,
            Tipo = TiposNotificacionIntermediacion.ActualizacionOmil,
            Titulo = "Compartimos tu contacto con una empresa",
            Mensaje = aviso,
            FechaUtc = ahora,
        });
        AgregarAuditoria(adminId, Roles.AdminOmil, solicitud.Id, "ContactoTalentoCompartido", ahora);
    }

    private void AgregarAuditoria(int actorId, string actorRol, int solicitudId, string accion, DateTimeOffset fecha) =>
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = actorId,
            ActorRol = actorRol,
            Accion = accion,
            Recurso = "SolicitudTalento",
            RecursoId = solicitudId.ToString(),
            Finalidad = actorRol == Roles.AdminOmil ? "IntermediacionOMIL" : "SeguimientoEmpresa",
            FechaUtc = fecha.UtcDateTime,
        });

    private static bool TransicionPermitida(string actual, string destino) =>
        (actual == EstadosSolicitudTalento.NuevaSolicitud
            && destino is EstadosSolicitudTalento.EnGestion or EstadosSolicitudTalento.CerradoSinColocacion)
        || (actual == EstadosSolicitudTalento.EnGestion
            && destino is EstadosSolicitudTalento.DerivadoEmpresa or EstadosSolicitudTalento.CerradoSinColocacion)
        || (actual == EstadosSolicitudTalento.DerivadoEmpresa
            && destino is EstadosSolicitudTalento.Colocado or EstadosSolicitudTalento.CerradoSinColocacion);

    private static PaginaDto<T> Paginar<T>(IReadOnlyList<T> filas, int total, int pagina, int tamanoPagina) =>
        new(pagina, tamanoPagina, total, (int)Math.Ceiling(total / (double)tamanoPagina), filas);
}
