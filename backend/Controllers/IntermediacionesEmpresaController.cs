using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

/// <summary>Solicitudes de intermediación creadas por la empresa autenticada.</summary>
[ApiController]
[Route("api/empresa/intermediaciones")]
[Authorize(Roles = Roles.Empresa)]
public sealed class IntermediacionesEmpresaController : ControllerBase
{
    private readonly IIntermediacionService _intermediacion;

    public IntermediacionesEmpresaController(IIntermediacionService intermediacion) =>
        _intermediacion = intermediacion;

    /// <summary>Solicita a la OMIL intermediar uno o más talentos seleccionados en la vitrina.</summary>
    /// <response code="201">Solicitudes creadas sin entregar datos personales del talento.</response>
    /// <response code="400">La selección o sus códigos no son válidos.</response>
    /// <response code="403">La empresa no está aprobada por la OMIL.</response>
    /// <response code="409">Ya existe una intermediación activa para uno o más talentos.</response>
    [HttpPost]
    [ProducesResponseType(typeof(IReadOnlyList<IntermediacionEmpresaDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Crear(
        [FromBody] CrearIntermediacionesEmpresaDto dto, CancellationToken ct)
    {
        var resultado = await _intermediacion.CrearEmpresaAsync(User.Id(), dto, ct);
        if (resultado.Exito)
            return CreatedAtAction(nameof(Listar), new { pagina = 1, tamanoPagina = 20 }, resultado.Valor);
        return ResponderError(resultado.Error!.Value, resultado.Campo, resultado.Mensaje);
    }

    /// <summary>Lista las intermediaciones de la empresa autenticada sin datos personales.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginaDto<IntermediacionEmpresaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> Listar(
        [FromQuery, Range(1, int.MaxValue)] int pagina = 1,
        [FromQuery, Range(1, 50)] int tamanoPagina = 20,
        CancellationToken ct = default)
    {
        var resultado = await _intermediacion.ListarEmpresaAsync(User.Id(), pagina, tamanoPagina, ct);
        return resultado.Exito
            ? Ok(resultado.Valor)
            : ResponderError(resultado.Error!.Value, resultado.Campo, resultado.Mensaje);
    }

    private ActionResult ResponderError(TipoError error, string? campo, string? mensaje)
    {
        if (error == TipoError.Validacion && campo is not null)
        {
            ModelState.AddModelError(campo, mensaje ?? "El valor no es válido.");
            return ValidationProblem(ModelState);
        }

        var status = error switch
        {
            TipoError.Conflicto => StatusCodes.Status409Conflict,
            TipoError.Prohibido => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest,
        };
        return Problem(mensaje, statusCode: status);
    }
}
