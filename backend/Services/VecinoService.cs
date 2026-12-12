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

        var nombreGuardado = await _almacenamiento.GuardarAsync(archivo, tipo, ct);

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
        usuario.ComprobantesResidencia.Add(NuevoComprobante(archivo, tipo, nombreGuardado));
        usuario.Consentimientos.Add(ConsentimientoFactory.Crear(
            usuario, TiposConsentimiento.DatosPersonales, true, "RegistroVecino", _privacidad, _reloj.GetUtcNow()));

        _db.Usuarios.Add(usuario);
        try
        {
            // Una sola llamada: usuario y comprobante se insertan en la misma transacción.
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2627 or 2601 })
        {
            // Otro registro con el mismo RUN o correo entró entre la verificación y el insert.
            await _almacenamiento.EliminarAsync(nombreGuardado, CancellationToken.None);
            return ResultadoRegistro.Falla(ErrorRegistro.CuentaExistente, MensajeCuentaExistente);
        }
        catch
        {
            await _almacenamiento.EliminarAsync(nombreGuardado, CancellationToken.None);
            throw;
        }

        _logger.LogInformation("Vecino {UsuarioId} registrado en estado {Estado}", usuario.Id, usuario.EstadoValidacion);

        return ResultadoRegistro.Ok(new RegistroVecinoRespuestaDto(
            usuario.Id,
            usuario.Email,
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
        return ResultadoRegistro.Ok(new RegistroVecinoRespuestaDto(usuario.Id, usuario.Email, usuario.EstadoValidacion,
            "Comprobante recibido. La OMIL revisará tu cuenta nuevamente."));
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
