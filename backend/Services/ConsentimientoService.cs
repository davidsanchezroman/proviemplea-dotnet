using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public sealed class ConsentimientoService : IConsentimientoService
{
    private readonly ApplicationDbContext _db;
    private readonly PrivacidadOptions _opciones;
    private readonly TimeProvider _reloj;

    public ConsentimientoService(
        ApplicationDbContext db,
        IOptions<PrivacidadOptions> opciones,
        TimeProvider reloj)
    {
        _db = db;
        _opciones = opciones.Value;
        _reloj = reloj;
    }

    public async Task<IReadOnlyList<EstadoConsentimientoDto>> ObtenerAsync(
        int usuarioId, string rol, CancellationToken ct = default)
    {
        var filas = await _db.Consentimientos.AsNoTracking()
            .Where(c => c.UsuarioId == usuarioId)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .ToListAsync(ct);

        var estados = filas.GroupBy(c => c.Tipo, StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(c => c.Tipo, StringComparer.Ordinal)
            .Select(Respuesta)
            .ToArray();
        await AuditarLecturaAsync(usuarioId, rol, "ConsultaEstadoConsentimientos", ct);
        return estados;
    }

    public async Task<IReadOnlyList<ConsentimientoHistorialDto>> HistorialAsync(
        int usuarioId, string rol, CancellationToken ct = default)
    {
        var filas = await _db.Consentimientos.AsNoTracking()
            .Where(c => c.UsuarioId == usuarioId)
            .OrderBy(c => c.FechaUtc).ThenBy(c => c.Id)
            .ToListAsync(ct);

        var historial = filas.Select(c => new ConsentimientoHistorialDto(
            c.Tipo, c.Aceptado, c.VersionDocumento, c.UrlDocumento, c.TextoConsentimiento,
            new DateTimeOffset(DateTime.SpecifyKind(c.FechaUtc, DateTimeKind.Utc)), c.Origen))
            .ToArray();
        await AuditarLecturaAsync(usuarioId, rol, "ConsultaHistorialConsentimientos", ct);
        return historial;
    }

    public async Task<Resultado<EstadoConsentimientoDto>> ActualizarAsync(
        int usuarioId, string rol, string tipo, bool aceptado, CancellationToken ct = default)
    {
        var usuario = await _db.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId, ct);
        if (usuario is null)
            return Resultado<EstadoConsentimientoDto>.NoEncontrado("No se encontró la cuenta.");

        if (tipo == TiposConsentimiento.InclusionLaboral && !aceptado)
        {
            var perfil = await _db.PerfilesLaborales.SingleOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
            if (perfil is not null) perfil.DiscapacidadLey21015 = null;
        }

        if (!aceptado && tipo is TiposConsentimiento.ContactoEmpresas or TiposConsentimiento.DatosPersonales)
            await RetirarContactosCompartidosAsync(usuarioId, ct);

        var fecha = _reloj.GetUtcNow();
        _db.Consentimientos.Add(ConsentimientoFactory.Crear(
            usuario, tipo, aceptado, "GestionConsentimientos", _opciones, fecha));
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = usuarioId,
            ActorRol = rol,
            Accion = aceptado ? "ConsentimientoAceptado" : "ConsentimientoRevocado",
            Recurso = "Consentimiento",
            RecursoId = tipo,
            Finalidad = "GestionDerechosTitular",
            FechaUtc = fecha.UtcDateTime,
        });
        await _db.SaveChangesAsync(ct);

        return Resultado<EstadoConsentimientoDto>.Ok(
            new EstadoConsentimientoDto(tipo, aceptado, _opciones.Version, fecha));
    }

    public async Task<Resultado<EstadoConsentimientoDto>> RegistrarContactoPresencialAsync(
        int adminId, int vecinoId, AutorizacionContactoPresencialDto dto, CancellationToken ct = default)
    {
        const string tipo = TiposConsentimiento.ContactoEmpresas;
        var vecino = await _db.Usuarios.SingleOrDefaultAsync(u => u.Id == vecinoId && u.TipoUsuario == Roles.Vecino, ct);
        if (vecino is null) return Resultado<EstadoConsentimientoDto>.NoEncontrado("No existe un vecino con ese id.");
        if (!vecino.Activo) return Resultado<EstadoConsentimientoDto>.Prohibido("La cuenta está bloqueada para cambios.");
        if (AccesosCuenta.De(vecino) == AccesosCuenta.Activo)
            return Resultado<EstadoConsentimientoDto>.Conflicto(
                "La persona tiene su propia cuenta: debe decidirlo en \"Privacidad y mis datos\".");
        if (dto.Acepta && !await TieneAceptacionAsync(vecinoId, TiposConsentimiento.DatosPersonales, ct))
            return Resultado<EstadoConsentimientoDto>.Conflicto(
                "La persona no tiene vigente su autorización de datos personales.");
        if (await TieneAceptacionAsync(vecinoId, tipo, ct) == dto.Acepta)
            return Resultado<EstadoConsentimientoDto>.Conflicto(
                dto.Acepta ? "Esta autorización ya está vigente." : "No hay una autorización vigente que retirar.");

        if (!dto.Acepta) await RetirarContactosCompartidosAsync(vecinoId, ct);
        var fecha = _reloj.GetUtcNow();
        _db.Consentimientos.Add(ConsentimientoFactory.Crear(
            vecino, tipo, dto.Acepta, VecinoService.OrigenPresencial, _opciones, fecha, dto.Respaldo.Trim()));
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = adminId,
            ActorRol = Roles.AdminOmil,
            Accion = dto.Acepta ? "ConsentimientoAceptado" : "ConsentimientoRevocado",
            Recurso = "Consentimiento",
            RecursoId = $"{tipo}:{vecinoId}",
            Finalidad = VecinoService.OrigenPresencial,
            FechaUtc = fecha.UtcDateTime,
        });
        await _db.SaveChangesAsync(ct);
        return Resultado<EstadoConsentimientoDto>.Ok(
            new EstadoConsentimientoDto(tipo, dto.Acepta, _opciones.Version, fecha));
    }

    /// <summary>
    /// Al retirar la autorización, los casos abiertos dejan de estar compartidos. Si vuelve a autorizar, la
    /// OMIL debe compartir otra vez (con un aviso nuevo). La entrega anterior queda en bitácora y auditoría.
    /// </summary>
    private async Task RetirarContactosCompartidosAsync(int vecinoId, CancellationToken ct)
    {
        var casos = await _db.SolicitudesTalento
            .Where(s => s.PerfilLaboral.UsuarioId == vecinoId && s.ProcesoActivo && s.ContactoCompartidoUtc != null)
            .ToListAsync(ct);
        foreach (var caso in casos)
        {
            caso.ContactoCompartidoUtc = null;
            caso.ContactoCompartidoPorId = null;
        }
    }

    public Task<bool> TieneAceptacionAsync(int usuarioId, string tipo, CancellationToken ct = default) =>
        _db.Consentimientos
            .Where(c => c.UsuarioId == usuarioId && c.Tipo == tipo)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .Select(c => c.Aceptado)
            .FirstOrDefaultAsync(ct);

    private async Task AuditarLecturaAsync(int usuarioId, string rol, string accion, CancellationToken ct)
    {
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = usuarioId,
            ActorRol = rol,
            Accion = accion,
            Recurso = "Consentimiento",
            RecursoId = usuarioId.ToString(),
            Finalidad = "DerechosTitular",
            FechaUtc = _reloj.GetUtcNow().UtcDateTime,
        });
        await _db.SaveChangesAsync(ct);
    }

    private static EstadoConsentimientoDto Respuesta(Consentimiento consentimiento) =>
        new(consentimiento.Tipo, consentimiento.Aceptado, consentimiento.VersionDocumento,
            new DateTimeOffset(DateTime.SpecifyKind(consentimiento.FechaUtc, DateTimeKind.Utc)));
}
