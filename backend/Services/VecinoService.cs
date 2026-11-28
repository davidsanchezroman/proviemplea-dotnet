using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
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
        if (archivo.Length == 0 || archivo.Length > _opciones.TamanoMaximoBytes)
            return ResultadoRegistro.Falla(ErrorRegistro.ArchivoInvalido,
                $"El comprobante debe pesar entre 1 byte y {_opciones.TamanoMaximoBytes / (1024 * 1024)} MB.");

        var tipo = await _almacenamiento.DetectarTipoAsync(archivo, ct);
        if (tipo is null)
            return ResultadoRegistro.Falla(ErrorRegistro.ArchivoInvalido,
                "El comprobante debe ser un PDF, PNG o JPG válido.");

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
        usuario.ComprobantesResidencia.Add(new ComprobanteResidencia
        {
            NombreArchivoOriginal = Path.GetFileName(archivo.FileName),
            RutaAlmacenamiento = nombreGuardado,
            TipoContenido = tipo.ContentType,
            TamanoBytes = (int)archivo.Length,
        });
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
            _almacenamiento.Eliminar(nombreGuardado);
            return ResultadoRegistro.Falla(ErrorRegistro.CuentaExistente, MensajeCuentaExistente);
        }
        catch
        {
            _almacenamiento.Eliminar(nombreGuardado);
            throw;
        }

        _logger.LogInformation("Vecino {UsuarioId} registrado en estado {Estado}", usuario.Id, usuario.EstadoValidacion);

        return ResultadoRegistro.Ok(new RegistroVecinoRespuestaDto(
            usuario.Id,
            usuario.Email,
            usuario.EstadoValidacion,
            "Registro recibido. La OMIL validará tu comprobante de residencia."));
    }
}
