using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public class AuthService : IAuthService
{
    public const string MensajeCredencialesInvalidas = "Correo o contraseña incorrectos.";

    // Hash de una contraseña cualquiera: se verifica contra él cuando el correo no existe,
    // para que la respuesta tarde lo mismo y no delate qué correos están registrados.
    private static readonly string HashFicticio = new PasswordHasher<Usuario>().HashPassword(new Usuario(), "contraseña-ficticia");

    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly ITokenService _tokens;
    private readonly TimeProvider _reloj;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        ApplicationDbContext db,
        IPasswordHasher<Usuario> hasher,
        ITokenService tokens,
        TimeProvider reloj,
        ILogger<AuthService> logger)
    {
        _db = db;
        _hasher = hasher;
        _tokens = tokens;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<ResultadoLogin> LoginAsync(LoginDto dto, CancellationToken ct = default)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var usuario = await _db.Usuarios.SingleOrDefaultAsync(u => u.Email == email, ct);

        var verificacion = VerificarClave(_hasher, usuario, dto.Password);
        if (verificacion == PasswordVerificationResult.Failed || usuario is null)
        {
            if (usuario is not null) _logger.LogWarning("Login fallido para el usuario {UsuarioId}", usuario.Id);
            return ResultadoLogin.Falla(ErrorLogin.CredencialesInvalidas, MensajeCredencialesInvalidas);
        }

        if (verificacion == PasswordVerificationResult.SuccessRehashNeeded)
        {
            usuario.PasswordHash = _hasher.HashPassword(usuario, dto.Password);
            await _db.SaveChangesAsync(ct);
        }

        // Solo se informa el rechazo cuando la contraseña es correcta.
        if (usuario.EstadoValidacion == EstadosValidacion.Rechazada)
        {
            var motivo = await MotivoRechazoAsync(usuario, ct);
            return ResultadoLogin.Falla(ErrorLogin.CuentaRechazada,
                "Tu cuenta fue rechazada por la OMIL."
                + (motivo is null ? "" : $" Motivo: {motivo}")
                + " Contacta a la oficina para más información.");
        }

        usuario.FechaUltimaActividadUtc = _reloj.GetUtcNow().UtcDateTime;
        await _db.SaveChangesAsync(ct);
        var (token, expira) = _tokens.Emitir(usuario);
        return ResultadoLogin.Ok(new LoginRespuestaDto(token, expira, usuario.Id, usuario.TipoUsuario, usuario.EstadoValidacion, usuario.DebeCambiarClave));
    }

    /// <summary>
    /// Verifica la contraseña de una cuenta activa. Si la cuenta no existe, está inactiva o
    /// anonimizada, verifica contra un hash ficticio y falla: la respuesta tarda lo mismo.
    /// </summary>
    internal static PasswordVerificationResult VerificarClave(IPasswordHasher<Usuario> hasher, Usuario? usuario, string clave)
    {
        if (usuario?.PasswordHash is null || !usuario.Activo)
        {
            hasher.VerifyHashedPassword(new Usuario(), HashFicticio, clave);
            return PasswordVerificationResult.Failed;
        }
        return hasher.VerifyHashedPassword(usuario, usuario.PasswordHash, clave);
    }

    // Sin auditoría: es el nombre de la propia cuenta para mostrarlo en la barra, no una consulta de datos personales.
    // UsuariosEmpresa tiene una fila por usuario como máximo (PK UsuarioId), así que no hace falta ordenar.
    public Task<SesionDto?> ObtenerSesionAsync(int usuarioId, CancellationToken ct = default) =>
        (from u in _db.Usuarios.AsNoTracking()
         where u.Id == usuarioId
         let m = _db.UsuariosEmpresa.FirstOrDefault(x => x.UsuarioId == u.Id)
         select new SesionDto(u.NombreCompleto, u.TipoUsuario, m == null ? null : m.Empresa.RazonSocial, m == null ? null : m.Rol))
            .SingleOrDefaultAsync(ct);

    /// <summary>Último motivo registrado por la OMIL (de la cuenta del vecino o de la empresa del usuario).</summary>
    private async Task<string?> MotivoRechazoAsync(Usuario usuario, CancellationToken ct)
    {
        var (tipo, cuentaId) = usuario.TipoUsuario == Roles.Empresa
            ? (TiposCuenta.Empresa, await _db.UsuariosEmpresa.Where(m => m.UsuarioId == usuario.Id).Select(m => (int?)m.EmpresaId).SingleOrDefaultAsync(ct))
            : (TiposCuenta.Vecino, (int?)usuario.Id);
        if (cuentaId is null) return null;

        return await _db.ValidacionesCuenta
            .Where(v => v.TipoCuenta == tipo && v.CuentaId == cuentaId && v.EstadoNuevo == EstadosValidacion.Rechazada
                // Corregir el RUN o el correo de una cuenta rechazada no es un motivo de rechazo.
                && !v.Motivo!.StartsWith(DatosTitularService.PrefijoIdentidad))
            .OrderByDescending(v => v.Fecha).ThenByDescending(v => v.Id)
            .Select(v => v.Motivo)
            .FirstOrDefaultAsync(ct);
    }
}
