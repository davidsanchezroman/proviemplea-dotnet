using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public sealed class SolicitudAnonimizacionService : ISolicitudAnonimizacionService
{
    private static readonly string[] EstadosProcesoActivo = ["Postulado", "EnRevision", "Preseleccionado"];

    private readonly ApplicationDbContext _db;
    private readonly IAlmacenamientoComprobantes _almacenamiento;
    private readonly PrivacidadOptions _opciones;
    private readonly TimeProvider _reloj;
    private readonly ILogger<SolicitudAnonimizacionService> _logger;

    public SolicitudAnonimizacionService(
        ApplicationDbContext db,
        IAlmacenamientoComprobantes almacenamiento,
        IOptions<PrivacidadOptions> opciones,
        TimeProvider reloj,
        ILogger<SolicitudAnonimizacionService> logger)
    {
        _db = db;
        _almacenamiento = almacenamiento;
        _opciones = opciones.Value;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<Resultado<SolicitudAnonimizacionDto>> SolicitarAsync(
        int usuarioId, string rol, CancellationToken ct = default)
    {
        if (rol == Roles.AdminOmil)
            return Resultado<SolicitudAnonimizacionDto>.Prohibido("La cuenta institucional requiere un proceso administrativo.");

        var usuario = await _db.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId, ct);
        if (usuario is null) return Resultado<SolicitudAnonimizacionDto>.NoEncontrado("No se encontró la cuenta.");

        var existente = await _db.SolicitudesAnonimizacion
            .Where(s => s.UsuarioId == usuarioId && s.Estado == EstadosSolicitudAnonimizacion.Pendiente)
            .OrderByDescending(s => s.Id)
            .FirstOrDefaultAsync(ct);
        if (existente is not null)
            return Resultado<SolicitudAnonimizacionDto>.Ok(Respuesta(existente));

        // Una cuenta desactivada por otro motivo (p. ej. un reclutador dado de baja, con un token
        // aún vigente) no puede abrir una solicitud: si la OMIL la rechaza, la cuenta se reactivaría.
        if (!usuario.Activo)
            return Resultado<SolicitudAnonimizacionDto>.Prohibido("La cuenta está desactivada.");

        var ahora = _reloj.GetUtcNow();
        usuario.Activo = false;
        _db.Consentimientos.Add(ConsentimientoFactory.Crear(
            usuario, TiposConsentimiento.DatosPersonales, false, "SolicitudAnonimizacion", _opciones, ahora));
        var solicitud = new SolicitudAnonimizacion
        {
            UsuarioId = usuarioId,
            FechaSolicitudUtc = ahora.UtcDateTime,
        };
        _db.SolicitudesAnonimizacion.Add(solicitud);
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = usuarioId,
            ActorRol = rol,
            Accion = "SolicitudAnonimizacion",
            Recurso = "DatosTitular",
            RecursoId = usuarioId.ToString(),
            Finalidad = "DerechosTitular",
            FechaUtc = ahora.UtcDateTime,
        });
        await _db.SaveChangesAsync(ct);
        return Resultado<SolicitudAnonimizacionDto>.Ok(Respuesta(solicitud));
    }

    public async Task<IReadOnlyList<SolicitudAnonimizacionAdminDto>> ListarPendientesAsync(
        int adminId, CancellationToken ct = default)
    {
        var solicitudes = await _db.SolicitudesAnonimizacion.AsNoTracking()
            .Where(s => s.Estado == EstadosSolicitudAnonimizacion.Pendiente)
            .OrderBy(s => s.FechaSolicitudUtc)
            .Select(s => new
            {
                s.Id,
                s.UsuarioId,
                TipoUsuario = s.Usuario.TipoUsuario,
                s.Estado,
                s.FechaSolicitudUtc,
            })
            .ToListAsync(ct);
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        foreach (var solicitud in solicitudes)
            _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
            {
                ActorUsuarioId = adminId,
                ActorRol = Roles.AdminOmil,
                Accion = "ConsultaSolicitudesAnonimizacion",
                Recurso = "SolicitudAnonimizacion",
                RecursoId = solicitud.Id.ToString(),
                Finalidad = "GestionDerechosTitular",
                FechaUtc = ahora,
            });
        if (solicitudes.Count > 0) await _db.SaveChangesAsync(ct);

        return solicitudes.Select(s => new SolicitudAnonimizacionAdminDto(
            s.Id, s.UsuarioId, s.TipoUsuario, s.Estado,
            new DateTimeOffset(DateTime.SpecifyKind(s.FechaSolicitudUtc, DateTimeKind.Utc)))).ToArray();
    }

    public async Task<Resultado<SolicitudAnonimizacionDto>> ResolverAsync(
        int adminId, int solicitudId, ResolverAnonimizacionDto dto, CancellationToken ct = default)
    {
        var solicitud = await _db.SolicitudesAnonimizacion
            .SingleOrDefaultAsync(s => s.Id == solicitudId && s.Estado == EstadosSolicitudAnonimizacion.Pendiente, ct);
        if (solicitud is null)
            return Resultado<SolicitudAnonimizacionDto>.NoEncontrado("No existe una solicitud pendiente con ese id.");

        var usuario = await _db.Usuarios.SingleAsync(u => u.Id == solicitud.UsuarioId, ct);
        var ahora = _reloj.GetUtcNow();
        // Los archivos se borran solo después de guardar: si el guardado falla, no se pierden.
        var rutasPorEliminar = new List<string>();
        if (dto.Completar)
        {
            var tieneProcesoActivo = await _db.Postulaciones.AnyAsync(p =>
                p.PerfilLaboral.UsuarioId == usuario.Id && EstadosProcesoActivo.Contains(p.Estado), ct);
            if (tieneProcesoActivo)
                return Resultado<SolicitudAnonimizacionDto>.Conflicto(
                    "La cuenta tiene postulaciones activas. Deben cerrarse o contar con una base de conservación aprobada antes de anonimizar.");

            // Una empresa en proceso con el vecino (NuevaSolicitud, EnGestion o DerivadoEmpresa) perdería
            // la trazabilidad: la OMIL debe finalizar esas solicitudes antes de anonimizar.
            var tieneSolicitudTalentoActiva = await _db.SolicitudesTalento.AnyAsync(s =>
                s.PerfilLaboral.UsuarioId == usuario.Id && s.ProcesoActivo, ct);
            if (tieneSolicitudTalentoActiva)
                return Resultado<SolicitudAnonimizacionDto>.Conflicto(
                    "La cuenta tiene solicitudes de talento en curso. La OMIL debe finalizarlas antes de anonimizar.");

            var comprobantes = await _db.ComprobantesResidencia
                .Where(c => c.UsuarioId == usuario.Id).ToListAsync(ct);
            rutasPorEliminar.AddRange(comprobantes.Select(c => c.RutaAlmacenamiento));
            _db.ComprobantesResidencia.RemoveRange(comprobantes);

            var perfil = await _db.PerfilesLaborales.SingleOrDefaultAsync(p => p.UsuarioId == usuario.Id, ct);
            if (perfil is not null)
            {
                var estudios = await _db.AntecedentesEducacionales
                    .Where(a => a.PerfilLaboralId == perfil.Id).ToListAsync(ct);
                var experiencias = await _db.ExperienciasLaborales
                    .Where(e => e.PerfilLaboralId == perfil.Id).ToListAsync(ct);
                var idiomas = await _db.IdiomasPerfil
                    .Where(i => i.PerfilLaboralId == perfil.Id).ToListAsync(ct);
                var cursos = await _db.CursosComplementarios
                    .Where(c => c.PerfilLaboralId == perfil.Id).ToListAsync(ct);
                _db.AntecedentesEducacionales.RemoveRange(estudios);
                _db.ExperienciasLaborales.RemoveRange(experiencias);
                _db.IdiomasPerfil.RemoveRange(idiomas);
                _db.CursosComplementarios.RemoveRange(cursos);
                perfil.CarreraOcupacion = "Perfil anonimizado";
                perfil.ResumenLaboral = null;
                perfil.PortafolioUrl = null;
                perfil.NivelEducacional = "Básica";
                perfil.AnosExperiencia = 0;
                perfil.PretensionRenta = null;
                perfil.CompetenciasTecnicas = null;
                // Columna legada que PerfilService sigue llenando para el filtro de la vitrina.
                perfil.Idiomas = null;
                perfil.DiscapacidadLey21015 = null;
                perfil.FechaActualizacion = ahora.UtcDateTime;
            }

            usuario.Run = $"ANON-RUN-{usuario.Id:D8}";
            usuario.NombreCompleto = $"Cuenta anonimizada {usuario.Id}";
            usuario.Email = $"anon-{usuario.Id}@example.invalid";
            usuario.Telefono = null;
            usuario.Direccion = null;
            usuario.ComunaId = null;
            usuario.PasswordHash = null;
            usuario.Activo = false;
        }
        else
        {
            // Rechazada: la cuenta vuelve a estar activa para que el titular pueda entrar y ver la
            // resolución. El consentimiento revocado al solicitar se mantiene: volver a la vitrina
            // exige que el titular lo otorgue de nuevo. Si mientras tanto su empresa lo dio de baja
            // (reclutador desactivado), sigue inactivo: el rechazo no deshace esa decisión (BL-100).
            // ponytail: solo reconoce la baja "DesactivacionMiembro"; si se agrega otra forma de
            // desactivar cuentas, debe registrarse en la auditoría y sumarse aquí.
            var recursoId = usuario.Id.ToString();
            var desactivadoDespues = await _db.AuditoriaAccesoDatos.AnyAsync(a =>
                a.Accion == "DesactivacionMiembro" && a.RecursoId == recursoId
                && a.FechaUtc >= solicitud.FechaSolicitudUtc, ct);
            usuario.Activo = !desactivadoDespues;
        }

        solicitud.Estado = dto.Completar
            ? EstadosSolicitudAnonimizacion.Completada
            : EstadosSolicitudAnonimizacion.Rechazada;
        solicitud.FechaResolucionUtc = ahora.UtcDateTime;
        solicitud.AdminId = adminId;
        solicitud.MotivoResolucion = dto.Motivo.Trim();
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = adminId,
            ActorRol = Roles.AdminOmil,
            Accion = dto.Completar ? "AnonimizacionCompletada" : "AnonimizacionRechazada",
            Recurso = "SolicitudAnonimizacion",
            RecursoId = solicitud.Id.ToString(),
            Finalidad = "GestionDerechosTitular",
            FechaUtc = ahora.UtcDateTime,
        });
        await _db.SaveChangesAsync(ct);
        // La decisión ya está guardada: si un archivo no se puede borrar, se registra y no se
        // revierte la anonimización (un reintento daría 404 porque la solicitud ya no está pendiente).
        foreach (var ruta in rutasPorEliminar)
        {
            try
            {
                await _almacenamiento.EliminarAsync(ruta, CancellationToken.None);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Azure.RequestFailedException)
            {
                _logger.LogWarning(ex, "No se pudo borrar el comprobante {Ruta} de la solicitud {SolicitudId}", ruta, solicitud.Id);
            }
        }
        return Resultado<SolicitudAnonimizacionDto>.Ok(Respuesta(solicitud));
    }

    private static SolicitudAnonimizacionDto Respuesta(SolicitudAnonimizacion solicitud) =>
        new(solicitud.Id, solicitud.Estado,
            new DateTimeOffset(DateTime.SpecifyKind(solicitud.FechaSolicitudUtc, DateTimeKind.Utc)));
}
