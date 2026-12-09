using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IAuthService
{
    Task<ResultadoLogin> LoginAsync(LoginDto dto, CancellationToken ct = default);

    /// <summary>Nombre y rol de la cuenta autenticada; null si no existe.</summary>
    Task<SesionDto?> ObtenerSesionAsync(int usuarioId, CancellationToken ct = default);
}

public enum ErrorLogin
{
    CredencialesInvalidas,
    CuentaRechazada
}

public record ResultadoLogin(LoginRespuestaDto? Sesion, ErrorLogin? Error, string? Mensaje)
{
    public static ResultadoLogin Ok(LoginRespuestaDto sesion) => new(sesion, null, null);
    public static ResultadoLogin Falla(ErrorLogin error, string mensaje) => new(null, error, mensaje);
}
