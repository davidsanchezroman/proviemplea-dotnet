using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VecinosController : ControllerBase
{
    // 5 MB de archivo + margen para los demás campos del formulario.
    internal const long LimiteFormulario = 6 * 1024 * 1024;

    private readonly IVecinoService _vecinoService;

    public VecinosController(IVecinoService vecinoService)
    {
        _vecinoService = vecinoService;
    }

    /// <summary>Registra un vecino con su comprobante de residencia. La cuenta queda en estado Pendiente.</summary>
    /// <response code="201">Cuenta creada en estado Pendiente.</response>
    /// <response code="400">Datos inválidos, comuna inexistente o archivo no permitido.</response>
    /// <response code="409">Ya existe una cuenta con ese RUN o correo.</response>
    [HttpPost("registro")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimiteFormulario)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteFormulario)]
    [ProducesResponseType(typeof(RegistroVecinoRespuestaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegistroVecinoRespuestaDto>> Registrar(
        [FromForm] RegistroVecinoDto dto, CancellationToken ct)
    {
        var resultado = await _vecinoService.RegistrarAsync(dto, ct);

        switch (resultado.Error)
        {
            case null:
                return StatusCode(StatusCodes.Status201Created, resultado.Vecino);
            case ErrorRegistro.ComunaInexistente:
                ModelState.AddModelError(nameof(dto.ComunaId), resultado.Mensaje!);
                return ValidationProblem(ModelState);
            case ErrorRegistro.ArchivoInvalido:
                ModelState.AddModelError(nameof(dto.Comprobante), resultado.Mensaje!);
                return ValidationProblem(ModelState);
            case ErrorRegistro.ConsentimientoRequerido:
                ModelState.AddModelError(nameof(dto.AceptaTratamientoDatos), resultado.Mensaje!);
                return ValidationProblem(ModelState);
            default:
                return Problem(resultado.Mensaje, statusCode: StatusCodes.Status409Conflict, title: "Cuenta existente");
        }
    }

    /// <summary>
    /// Un vecino rechazado adjunta un comprobante nuevo (se identifica con correo y contraseña,
    /// porque no puede iniciar sesión). La cuenta vuelve a Pendiente para una nueva revisión.
    /// </summary>
    /// <response code="200">Comprobante recibido; cuenta en Pendiente.</response>
    /// <response code="400">Archivo no permitido o datos faltantes.</response>
    /// <response code="401">Correo o contraseña incorrectos (mensaje genérico).</response>
    /// <response code="409">La cuenta no está rechazada.</response>
    /// <response code="429">Demasiados intentos; reintentar en un minuto.</response>
    [HttpPost("comprobante")]
    [EnableRateLimiting(AuthController.PoliticaLimiteLogin)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(LimiteFormulario)]
    [RequestFormLimits(MultipartBodyLengthLimit = LimiteFormulario)]
    [ProducesResponseType(typeof(RegistroVecinoRespuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RegistroVecinoRespuestaDto>> SubirComprobante(
        [FromForm] NuevoComprobanteDto dto, CancellationToken ct)
    {
        var resultado = await _vecinoService.SubirComprobanteTrasRechazoAsync(dto, ct);

        switch (resultado.Error)
        {
            case null:
                return Ok(resultado.Vecino);
            case ErrorRegistro.ArchivoInvalido:
                ModelState.AddModelError(nameof(dto.Comprobante), resultado.Mensaje!);
                return ValidationProblem(ModelState);
            case ErrorRegistro.CredencialesInvalidas:
                return Problem(resultado.Mensaje, statusCode: StatusCodes.Status401Unauthorized, title: "Credenciales inválidas");
            default:
                return Problem(resultado.Mensaje, statusCode: StatusCodes.Status409Conflict, title: "Cuenta no rechazada");
        }
    }
}
