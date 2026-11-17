using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

[ApiController]
[Route("api/[controller]")]
[AllowAnonymous]
public class AuthController : ControllerBase
{
    public const string PoliticaLimiteLogin = "login";

    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>Inicia sesión con correo y contraseña y devuelve un token JWT.</summary>
    /// <response code="200">Credenciales válidas.</response>
    /// <response code="401">Correo o contraseña incorrectos (mensaje genérico).</response>
    /// <response code="403">Cuenta rechazada por la OMIL.</response>
    /// <response code="429">Demasiados intentos; reintentar en un minuto.</response>
    [HttpPost("login")]
    [EnableRateLimiting(PoliticaLimiteLogin)]
    [ProducesResponseType(typeof(LoginRespuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<LoginRespuestaDto>> Login([FromBody] LoginDto dto, CancellationToken ct)
    {
        var resultado = await _authService.LoginAsync(dto, ct);

        return resultado.Error switch
        {
            null => Ok(resultado.Sesion),
            ErrorLogin.CuentaRechazada => Problem(resultado.Mensaje, statusCode: StatusCodes.Status403Forbidden, title: "Cuenta rechazada"),
            _ => Problem(resultado.Mensaje, statusCode: StatusCodes.Status401Unauthorized, title: "Credenciales inválidas"),
        };
    }
}
