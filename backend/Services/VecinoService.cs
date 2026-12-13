using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Validation;

namespace ProviEmplea.Services;

public class VecinoService : IVecinoService
{
    private const string MensajeCuentaExistente = "Ya existe una cuenta registrada con ese RUN o correo.";

    private readonly ApplicationDbContext _db;
    private readonly IAlmacenamientoComprobantes _almacenamiento;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly AlmacenamientoOptions _opciones;
    private readonly PrivacidadOptions _privacidad;
    private readonly TimeProvider _reloj;
    private readonly ILogger<VecinoService> _logger;

    public VecinoService(
        ApplicationDbContext db,
        IAlmacenamientoComprobantes almacenamiento,
        IPasswordHasher<Usuario> hasher,
        IOptions<AlmacenamientoOptions> opciones,
        IOptions<PrivacidadOptions> privacidad,
        TimeProvider reloj,
        ILogger<VecinoService> logger)
    {
        _db = db;
        _almacenamiento = almacenamiento;
        _hasher = hasher;
        _opciones = opciones.Value;
        _privacidad = privacidad.Value;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<ResultadoRegistro> RegistrarAsync(RegistroVecinoDto dto, CancellationToken ct = default)
    {
        if (!dto.AceptaTratamientoDatos)
            return ResultadoRegistro.Falla(ErrorRegistro.ConsentimientoRequerido,
                "Debes aceptar la autorización de tratamiento de datos para registrarte.");

        // El DTO ya pasó la validación de modelo, así que el RUN es válido.
        var run = RunChileno.Normalizar(dto.Run)!;
        var email = dto.Email.Trim().ToLowerInvariant();

        if (!await _db.Comunas.AnyAsync(c => c.Id == dto.ComunaId, ct))
            return ResultadoRegistro.Falla(ErrorRegistro.ComunaInexistente, "La comuna indicada no existe.");

        var archivo = dto.Comprobante;
        var (tipo, errorArchivo) = await ValidarComprobanteAsync(archivo, ct);
        if (tipo is null)
            return ResultadoRegistro.Falla(ErrorRegistro.ArchivoInvalido, errorArchivo!);

        // Mensaje genérico: no revelar si el RUN o el correo ya están registrados.
        if (await _db.Usuarios.AnyAsync(u => u.Run == run || u.Email == email, ct))
            return ResultadoRegistro.Falla(ErrorRegistro.CuentaExistente, MensajeCuentaExistente);

        var usuario = new Usuario
        {
            Run = run,
            NombreCompleto = dto.NombreCompleto.Trim(),
            Email = email,
            Telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : dto.Telefono.Trim(),
            Direccion = string.IsNullOrWhiteSpace(dto.Direccion) ? null : dto.Direccion.Trim(),
            ComunaId = dto.ComunaId,
            TipoUsuario = "Vecino",
            EstadoValidacion = EstadosValidacion.Pendiente,
        };
        usuario.PasswordHash = _hasher.HashPassword(usuario, dto.Password);
        usuario.Consentimientos.Add(ConsentimientoFactory.Crear(
            usuario, TiposConsentimiento.DatosPersonales, true, "RegistroVecino", _privacidad, _reloj.GetUtcNow()));

        if (!await GuardarNuevoAsync(usuario, archivo, tipo, ct))
            return ResultadoRegistro.Falla(ErrorRegistro.CuentaExistente, MensajeCuentaExistente);

        _logger.LogInformation("Vecino {UsuarioId} registrado en estado {Estado}", usuario.Id, usuario.EstadoValidacion);

        return ResultadoRegistro.Ok(new RegistroVecinoRespuestaDto(
            usuario.Id,
            email,
            usuario.EstadoValidacion,
            "Registro recibido. La OMIL validará tu comprobante de residencia."));
    }

    /// <summary>
    /// Un vecino rechazado (que no puede iniciar sesión) adjunta un comprobante nuevo con su correo
    /// y contraseña. Se conservan los anteriores y la cuenta vuelve a Pendiente para que la OMIL la
    /// revise otra vez. Mismo mensaje que el login ante credenciales inválidas.
    /// </summary>
    public async Task<ResultadoRegistro> SubirComprobanteTrasRechazoAsync(NuevoComprobanteDto dto, CancellationToken ct = default)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var usuario = await _db.Usuarios.SingleOrDefaultAsync(u => u.Email == email && u.TipoUsuario == Roles.Vecino, ct);
        if (AuthService.VerificarClave(_hasher, usuario, dto.Password) == PasswordVerificationResult.Failed)
            return ResultadoRegistro.Falla(ErrorRegistro.CredencialesInvalidas, AuthService.MensajeCredencialesInvalidas);

        if (usuario!.EstadoValidacion != EstadosValidacion.Rechazada)
            return ResultadoRegistro.Falla(ErrorRegistro.CuentaNoRechazada,
                "Tu cuenta no está rechazada: inicia sesión para ver su estado.");

        var (tipo, errorArchivo) = await ValidarComprobanteAsync(dto.Comprobante, ct);
        if (tipo is null)
            return ResultadoRegistro.Falla(ErrorRegistro.ArchivoInvalido, errorArchivo!);

        // ponytail: sin control de concurrencia; si la OMIL decide en el mismo instante, gana la
        // última escritura. Para blindarlo, actualizar el estado con WHERE EstadoValidacion = 'Rechazada'.
        var nombreGuardado = await _almacenamiento.GuardarAsync(dto.Comprobante, tipo, ct);
        usuario.ComprobantesResidencia.Add(NuevoComprobante(dto.Comprobante, tipo, nombreGuardado));
        usuario.EstadoValidacion = EstadosValidacion.Pendiente;
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = usuario.Id,
            ActorRol = Roles.Vecino,
            Accion = "Rectificacion",
            Recurso = "Comprobante",
            RecursoId = usuario.Id.ToString(),
            Finalidad = "ValidacionResidencia",
            FechaUtc = _reloj.GetUtcNow().UtcDateTime,
        });
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            await _almacenamiento.EliminarAsync(nombreGuardado, CancellationToken.None);
            throw;
        }

        _logger.LogInformation("Vecino {UsuarioId} subió un comprobante nuevo tras el rechazo", usuario.Id);
        return ResultadoRegistro.Ok(new RegistroVecinoRespuestaDto(usuario.Id, email, usuario.EstadoValidacion,
            "Comprobante recibido. La OMIL revisará tu cuenta nuevamente."));
    }

    public async Task<Resultado<AccesoEntregadoDto>> CrearPorOmilAsync(int adminId, AltaVecinoOmilDto dto, CancellationToken ct = default)
    {
        var run = RunChileno.Normalizar(dto.Run)!;
        var email = string.IsNullOrWhiteSpace(dto.Email) ? null : dto.Email.Trim().ToLowerInvariant();

        if (!await _db.Comunas.AnyAsync(c => c.Id == dto.ComunaId, ct))
            return Resultado<AccesoEntregadoDto>.Invalido(nameof(dto.ComunaId), "La comuna indicada no existe.");
        var (tipo, errorArchivo) = await ValidarComprobanteAsync(dto.Comprobante, ct);
        if (tipo is null)
            return Resultado<AccesoEntregadoDto>.Invalido(nameof(dto.Comprobante), errorArchivo!);

        // A la OMIL sí se le dice cuál de los dos se repite: ya ve los datos de todas las cuentas.
        if (await _db.Usuarios.AnyAsync(u => u.Run == run, ct))
            return Resultado<AccesoEntregadoDto>.Conflicto("Ya existe una cuenta con ese RUN. Búscala en Gestión de Talentos.");
        if (email is not null && await _db.Usuarios.AnyAsync(u => u.Email == email, ct))
            return Resultado<AccesoEntregadoDto>.Conflicto("Ese correo ya lo usa otra cuenta.");

        var usuario = new Usuario
        {
            Run = run,
            NombreCompleto = dto.NombreCompleto.Trim(),
            Email = email,
            Telefono = string.IsNullOrWhiteSpace(dto.Telefono) ? null : dto.Telefono.Trim(),
            Direccion = string.IsNullOrWhiteSpace(dto.Direccion) ? null : dto.Direccion.Trim(),
            ComunaId = dto.ComunaId,
            TipoUsuario = Roles.Vecino,
            EstadoValidacion = EstadosValidacion.Aprobada,   // el ejecutivo vio el comprobante
            CreadoPorAdminId = adminId,
        };
        var clave = email is null ? null : ClaveTemporal.Asignar(usuario, _hasher);

        var respaldo = dto.RespaldoConsentimiento.Trim();
        usuario.Consentimientos.Add(ConsentimientoFactory.Crear(
            usuario, TiposConsentimiento.DatosPersonales, true, OrigenPresencial, _privacidad, _reloj.GetUtcNow(), respaldo));
        if (dto.AceptaInclusion)
            usuario.Consentimientos.Add(ConsentimientoFactory.Crear(
                usuario, TiposConsentimiento.InclusionLaboral, true, OrigenPresencial, _privacidad, _reloj.GetUtcNow(), respaldo));
        if (dto.AceptaContactoEmpresas)
            usuario.Consentimientos.Add(ConsentimientoFactory.Crear(
                usuario, TiposConsentimiento.ContactoEmpresas, true, OrigenPresencial, _privacidad, _reloj.GetUtcNow(), respaldo));

        if (!await GuardarNuevoAsync(usuario, dto.Comprobante, tipo, ct))
            return Resultado<AccesoEntregadoDto>.Conflicto(MensajeCuentaExistente);

        // Necesitan el id ya asignado. El autor quedó guardado con la cuenta (CreadoPorAdminId).
        _db.ValidacionesCuenta.Add(new ValidacionCuenta
        {
            TipoCuenta = TiposCuenta.Vecino,
            CuentaId = usuario.Id,
            EstadoNuevo = EstadosValidacion.Aprobada,
            Motivo = MotivoAltaPresencial,
            AdminId = adminId,
            Fecha = _reloj.GetUtcNow().UtcDateTime,
        });
        Auditar(adminId, "Creacion", "Vecino", usuario.Id);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Admin {AdminId} creó al vecino {UsuarioId} en atención presencial", adminId, usuario.Id);
        return Resultado<AccesoEntregadoDto>.Ok(new AccesoEntregadoDto(usuario.Id, email, clave));
    }

    public async Task<Resultado<AccesoEntregadoDto>> EntregarAccesoAsync(int adminId, int vecinoId, CancellationToken ct = default)
    {
        var usuario = await _db.Usuarios.SingleOrDefaultAsync(u => u.Id == vecinoId && u.TipoUsuario == Roles.Vecino, ct);
        if (usuario is null) return Resultado<AccesoEntregadoDto>.NoEncontrado("No existe un vecino con ese id.");
        if (!usuario.Activo) return Resultado<AccesoEntregadoDto>.Prohibido("La cuenta está bloqueada para cambios.");
        if (usuario.Email is null) return Resultado<AccesoEntregadoDto>.Conflicto("Agrega primero el correo de la persona.");
        // Con clave propia no se reemplaza: permitiría a un ejecutivo entrar a la cuenta de otro.
        if (usuario.PasswordHash is not null && !usuario.DebeCambiarClave)
            return Resultado<AccesoEntregadoDto>.Conflicto("La persona ya tiene su propia contraseña.");

        var clave = ClaveTemporal.Asignar(usuario, _hasher);
        Auditar(adminId, "EntregaAcceso", "Credenciales", usuario.Id);
        await _db.SaveChangesAsync(ct);
        return Resultado<AccesoEntregadoDto>.Ok(new AccesoEntregadoDto(usuario.Id, usuario.Email, clave));
    }

    /// <summary>Origen del consentimiento firmado en la oficina.</summary>
    public const string OrigenPresencial = "AtencionPresencialOMIL";
    internal const string MotivoAltaPresencial = "Cuenta creada por la OMIL en atención presencial.";

    private void Auditar(int adminId, string accion, string recurso, int vecinoId) =>
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = adminId,
            ActorRol = Roles.AdminOmil,
            Accion = accion,
            Recurso = recurso,
            RecursoId = vecinoId.ToString(),
            Finalidad = OrigenPresencial,
            FechaUtc = _reloj.GetUtcNow().UtcDateTime,
        });

    /// <summary>
    /// Guarda el archivo e inserta usuario, comprobante y consentimientos en una transacción. False si
    /// otro registro con el mismo RUN o correo entró entre la verificación y el insert.
    /// </summary>
    private async Task<bool> GuardarNuevoAsync(Usuario usuario, IFormFile archivo, TipoArchivo tipo, CancellationToken ct)
    {
        var nombreGuardado = await _almacenamiento.GuardarAsync(archivo, tipo, ct);
        usuario.ComprobantesResidencia.Add(NuevoComprobante(archivo, tipo, nombreGuardado));
        _db.Usuarios.Add(usuario);
        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (Exception ex)
        {
            await _almacenamiento.EliminarAsync(nombreGuardado, CancellationToken.None);
            if (ex is DbUpdateException { InnerException: SqlException { Number: 2627 or 2601 } }) return false;
            throw;
        }
    }

    /// <summary>Tamaño y tipo real (por sus primeros bytes) del comprobante; mensaje de error si no sirve.</summary>
    private async Task<(TipoArchivo? Tipo, string? Error)> ValidarComprobanteAsync(IFormFile archivo, CancellationToken ct)
    {
        if (archivo.Length == 0 || archivo.Length > _opciones.TamanoMaximoBytes)
            return (null, $"El comprobante debe pesar entre 1 byte y {_opciones.TamanoMaximoBytes / (1024 * 1024)} MB.");

        var tipo = await _almacenamiento.DetectarTipoAsync(archivo, ct);
        return tipo is null ? (null, "El comprobante debe ser un PDF, PNG o JPG válido.") : (tipo, null);
    }

    private static ComprobanteResidencia NuevoComprobante(IFormFile archivo, TipoArchivo tipo, string nombreGuardado) => new()
    {
        NombreArchivoOriginal = Path.GetFileName(archivo.FileName),
        RutaAlmacenamiento = nombreGuardado,
        TipoContenido = tipo.ContentType,
        TamanoBytes = (int)archivo.Length,
    };
}
