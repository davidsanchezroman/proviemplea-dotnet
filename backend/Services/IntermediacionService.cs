using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public sealed class IntermediacionService : IIntermediacionService
{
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
        var empresaId = await _db.UsuariosEmpresa.AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId && m.Usuario.Activo
                && m.Empresa.EstadoValidacion == EstadosValidacion.Aprobada)
            .Select(m => (int?)m.EmpresaId)
            .SingleOrDefaultAsync(ct);
        if (empresaId is null)
            return Resultado<PaginaDto<IntermediacionEmpresaDto>>.Prohibido(
                "Tu empresa aún no ha sido aprobada por la OMIL.");

        var consulta = _db.SolicitudesTalento.AsNoTracking()
            .Where(s => s.EmpresaId == empresaId.Value);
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
                s.FechaUltimaActualizacionUtc))
            .ToListAsync(ct);
        return Resultado<PaginaDto<IntermediacionEmpresaDto>>.Ok(
            Paginar(filas, total, pagina, tamanoPagina));
    }

    public async Task<IntermediacionOmilPaginaDto> ListarOmilAsync(
        string? estado, bool soloInclusionLey21015, string? busqueda,
        int pagina, int tamanoPagina, CancellationToken ct = default)
    {
        var consulta = _db.SolicitudesTalento.AsNoTracking();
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
                s.FechaUltimaActualizacionUtc))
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

    public async Task<Resultado<IntermediacionDetalleOmilDto>> ObtenerOmilAsync(
        int adminId, int solicitudId, CancellationToken ct = default)
    {
        if (!await EsAdminActivoAsync(adminId, ct))
            return Resultado<IntermediacionDetalleOmilDto>.Prohibido("La cuenta OMIL no está habilitada.");

        var solicitud = await _db.SolicitudesTalento
            .Include(s => s.PerfilLaboral).ThenInclude(p => p.Usuario)
            .Include(s => s.Empresa).ThenInclude(e => e.Usuario)
            .Include(s => s.Bitacora).ThenInclude(b => b.Actor)
            .SingleOrDefaultAsync(s => s.Id == solicitudId, ct);
        if (solicitud is null)
            return Resultado<IntermediacionDetalleOmilDto>.NoEncontrado(
                "No existe una solicitud de intermediación con ese id.");

        var talento = solicitud.PerfilLaboral.Usuario;
        if (talento.TipoUsuario != Roles.Vecino || !talento.Activo
            || talento.EstadoValidacion != EstadosValidacion.Aprobada)
            return Resultado<IntermediacionDetalleOmilDto>.Conflicto(
                "El talento ya no está habilitado para la gestión de intermediación.");

        var consentimientoVigente = await _db.Consentimientos.AsNoTracking()
            .Where(c => c.UsuarioId == talento.Id && c.Tipo == TiposConsentimiento.DatosPersonales)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .Select(c => (bool?)c.Aceptado).FirstOrDefaultAsync(ct);
        if (consentimientoVigente != true)
            return Resultado<IntermediacionDetalleOmilDto>.Prohibido(
                "El talento no tiene consentimiento vigente para el tratamiento de sus datos.");

        var codigo = CodigoTalento.Formatear(solicitud.PerfilLaboralId);
        var cvCiego = await _db.Vitrina.AsNoTracking()
            .SingleOrDefaultAsync(v => v.CodigoTalento == codigo, ct);
        if (cvCiego is null)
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
            solicitud.CargoReferencia,
            solicitud.MensajeEmpresa,
            solicitud.MotivoCierre,
            solicitud.IdEjecutivoOmilAsignado,
            solicitud.FechaSolicitudUtc,
            solicitud.FechaUltimaActualizacionUtc,
            new TalentoIntermediacionPiiDto(
                talento.Id, talento.Run, talento.NombreCompleto, talento.Email, talento.Telefono),
            TalentoVitrinaMapper.ADto(cvCiego),
            new EmpresaContactoIntermediacionDto(
                solicitud.Empresa.RutEmpresa,
                solicitud.Empresa.RazonSocial,
                solicitud.Empresa.Usuario.NombreCompleto,
                solicitud.Empresa.Usuario.Email,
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
                    b.FechaRegistro))
                .ToArray());

        await _db.SaveChangesAsync(ct);
        return Resultado<IntermediacionDetalleOmilDto>.Ok(detalle);
    }

    public async Task<Resultado<IntermediacionEstadoActualizadoDto>> CambiarEstadoAsync(
        int adminId, int solicitudId, CambiarEstadoIntermediacionDto dto, CancellationToken ct = default)
    {
        if (!await EsAdminActivoAsync(adminId, ct))
            return Resultado<IntermediacionEstadoActualizadoDto>.Prohibido("La cuenta OMIL no está habilitada.");

        var solicitud = await _db.SolicitudesTalento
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

        var ahora = _reloj.GetUtcNow();
        var anterior = solicitud.Estado;
        solicitud.Estado = dto.Estado;
        solicitud.IdEjecutivoOmilAsignado ??= adminId;
        solicitud.FechaUltimaActualizacionUtc = ahora;
        solicitud.MotivoCierre = dto.Estado == EstadosSolicitudTalento.CerradoSinColocacion
            ? dto.MotivoCierre!.Trim()
            : null;
        solicitud.ProcesoActivo = dto.Estado is not (
            EstadosSolicitudTalento.Colocado or EstadosSolicitudTalento.CerradoSinColocacion);
        if (anterior == EstadosSolicitudTalento.NuevaSolicitud
            && dto.Estado == EstadosSolicitudTalento.EnGestion)
            solicitud.FechaAutorizacionUtc = ahora;

        var tipoAccion = dto.Estado switch
        {
            EstadosSolicitudTalento.DerivadoEmpresa => TiposAccionIntermediacion.Derivacion,
            EstadosSolicitudTalento.CerradoSinColocacion => TiposAccionIntermediacion.Cierre,
            _ => TiposAccionIntermediacion.CambioEstado,
        };
        _db.BitacoraIntermediacion.Add(new BitacoraIntermediacion
        {
            IdSolicitud = solicitud.Id,
            ActorUsuarioId = adminId,
            ActorRol = Roles.AdminOmil,
            TipoAccion = tipoAccion,
            EstadoAnterior = anterior,
            EstadoNuevo = solicitud.Estado,
            Observacion = dto.Observacion.Trim(),
            FechaRegistro = ahora,
        });
        AgregarAuditoria(adminId, solicitud.Id, "CambioEstadoIntermediacion", ahora);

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

    public async Task<Resultado<BitacoraIntermediacionDto>> AgregarBitacoraAsync(
        int adminId, int solicitudId, AgregarBitacoraIntermediacionDto dto, CancellationToken ct = default)
    {
        if (!await EsAdminActivoAsync(adminId, ct))
            return Resultado<BitacoraIntermediacionDto>.Prohibido("La cuenta OMIL no está habilitada.");

        var solicitud = await _db.SolicitudesTalento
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
            FechaRegistro = ahora,
        };
        solicitud.FechaUltimaActualizacionUtc = ahora;
        _db.BitacoraIntermediacion.Add(entrada);
        AgregarAuditoria(adminId, solicitud.Id, "NotaIntermediacion", ahora);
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
            entrada.FechaRegistro));
    }

    private Task<bool> EsAdminActivoAsync(int adminId, CancellationToken ct) =>
        _db.Usuarios.AnyAsync(u => u.Id == adminId && u.Activo && u.TipoUsuario == Roles.AdminOmil, ct);

    private void AgregarAuditoria(int adminId, int solicitudId, string accion, DateTimeOffset fecha) =>
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = adminId,
            ActorRol = Roles.AdminOmil,
            Accion = accion,
            Recurso = "SolicitudTalento",
            RecursoId = solicitudId.ToString(),
            Finalidad = "IntermediacionOMIL",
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
