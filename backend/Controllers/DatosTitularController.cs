using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

[ApiController]
[Route("api/usuarios/me")]
[Authorize]
public sealed class DatosTitularController : ControllerBase
{
    public const string PoliticaLimiteContrasena = "contrasena";

    private readonly IDatosTitularService _datos;
    private readonly ISolicitudAnonimizacionService _anonimizacion;

    public DatosTitularController(IDatosTitularService datos, ISolicitudAnonimizacionService anonimizacion)
    {
        _datos = datos;
        _anonimizacion = anonimizacion;
    }

    /// <summary>Consulta los datos personales de la cuenta autenticada.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(DatosTitularDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> Obtener(CancellationToken ct) =>
        Responder(await _datos.ObtenerAsync(User.Id(), ct));

    /// <summary>Corrige los datos propios de la cuenta autenticada.</summary>
    [HttpPut]
    [ProducesResponseType(typeof(DatosTitularDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> Actualizar([FromBody] ActualizarDatosTitularDto dto, CancellationToken ct) =>
        Responder(await _datos.ActualizarAsync(User.Id(), dto, ct));

    /// <summary>Descarga lógica de los datos propios en formato JSON.</summary>
    [HttpGet("exportacion")]
    [ProducesResponseType(typeof(ExportacionTitularDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> Exportar(CancellationToken ct) =>
        Responder(await _datos.ExportarAsync(User.Id(), ct));

    /// <summary>Bloquea la cuenta y crea una solicitud de anonimización para revisión administrativa.</summary>
    [HttpPost("anonimizacion")]
    [ProducesResponseType(typeof(SolicitudAnonimizacionDto), StatusCodes.Status202Accepted)]
    public async Task<ActionResult> SolicitarAnonimizacion(CancellationToken ct)
    {
        var resultado = await _anonimizacion.SolicitarAsync(User.Id(), RolActual(), ct);
        return Responder(resultado, solicitud => AcceptedAtAction(nameof(Obtener), solicitud));
    }

    /// <summary>Cambia la contraseña de la cuenta autenticada; exige la actual.</summary>
    /// <response code="204">Contraseña cambiada.</response>
    /// <response code="400">Contraseña actual incorrecta o nueva inválida.</response>
    /// <response code="429">Demasiados intentos; reintentar en un minuto.</response>
    [HttpPut("contrasena")]
    [PermiteClaveTemporal]
    [EnableRateLimiting(PoliticaLimiteContrasena)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult> CambiarContrasena([FromBody] CambiarContrasenaDto dto, CancellationToken ct) =>
        Responder(await _datos.CambiarContrasenaAsync(User.Id(), dto, ct), _ => NoContent());

    private string RolActual() => User.FindFirst(TokenService.ClaimRol)?.Value ?? "Desconocido";

    private ActionResult Responder<T>(Resultado<T> resultado, Func<T, ActionResult>? exito = null)
    {
        if (resultado.Exito) return exito is null ? Ok(resultado.Valor) : exito(resultado.Valor!);
        var status = resultado.Error switch
        {
            TipoError.Validacion => StatusCodes.Status400BadRequest,
            TipoError.Conflicto => StatusCodes.Status409Conflict,
            TipoError.Prohibido => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status404NotFound,
        };
        if (resultado.Error == TipoError.Validacion && resultado.Campo is not null)
            ModelState.AddModelError(resultado.Campo, resultado.Mensaje!);
        return status == StatusCodes.Status400BadRequest
            ? ValidationProblem(ModelState)
            : Problem(resultado.Mensaje, statusCode: status);
    }
}
