using Microsoft.AspNetCore.Mvc;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VecinosController : ControllerBase
{
    // 5 MB de archivo + margen para los demás campos del formulario.
    private const long LimiteFormulario = 6 * 1024 * 1024;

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
}
