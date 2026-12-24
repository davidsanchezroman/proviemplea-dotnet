using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

/// <summary>Seguimiento y avisos de intermediación para el talento autenticado.</summary>
[ApiController]
[Route("api/vecinos/me")]
[Authorize(Roles = Roles.Vecino)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class SeguimientoTalentoController : ControllerBase
{
    private readonly IIntermediacionService _intermediacion;

    public SeguimientoTalentoController(IIntermediacionService intermediacion) =>
        _intermediacion = intermediacion;

    /// <summary>Lista únicamente los procesos asociados al perfil del titular autenticado.</summary>
    [HttpGet("intermediaciones")]
    [ProducesResponseType(typeof(PaginaDto<IntermediacionTalentoResumenDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult> ListarIntermediaciones(
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La página debe ser 1 o mayor.")] int pagina = 1,
        [FromQuery, Range(1, 50, ErrorMessage = "El tamaño de página debe estar entre 1 y 50.")] int tamanoPagina = 20,
        CancellationToken ct = default) =>
        Responder(await _intermediacion.ListarTalentoAsync(User.Id(), pagina, tamanoPagina, ct));

    /// <summary>Consulta un proceso propio y los eventos explícitamente visibles para el titular.</summary>
    [HttpGet("intermediaciones/{id:int}")]
    [ProducesResponseType(typeof(IntermediacionTalentoDetalleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ObtenerIntermediacion(int id, CancellationToken ct) =>
        Responder(await _intermediacion.ObtenerTalentoAsync(User.Id(), id, ct));

    /// <summary>Lista avisos persistentes y el total de avisos no leídos del titular.</summary>
    [HttpGet("notificaciones")]
    [ProducesResponseType(typeof(NotificacionesTalentoPaginaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> ListarNotificaciones(
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La página debe ser 1 o mayor.")] int pagina = 1,
        [FromQuery, Range(1, 50, ErrorMessage = "El tamaño de página debe estar entre 1 y 50.")] int tamanoPagina = 20,
        CancellationToken ct = default) =>
        Responder(await _intermediacion.ListarNotificacionesTalentoAsync(
            User.Id(), pagina, tamanoPagina, ct));

    /// <summary>Marca como leído un aviso propio; repetir la operación es seguro.</summary>
    [HttpPatch("notificaciones/{id:long}/leida")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> MarcarLeida(long id, CancellationToken ct)
    {
        var resultado = await _intermediacion.MarcarNotificacionTalentoLeidaAsync(
            User.Id(), id, ct);
        if (resultado.Exito) return NoContent();
        var estado = resultado.Error == TipoError.Prohibido
            ? StatusCodes.Status403Forbidden
            : StatusCodes.Status404NotFound;
        return Problem(resultado.Mensaje, statusCode: estado);
    }

    private ActionResult Responder<T>(Resultado<T> resultado)
    {
        if (resultado.Exito) return Ok(resultado.Valor);
        var estado = resultado.Error switch
        {
            TipoError.Prohibido => StatusCodes.Status403Forbidden,
            TipoError.NoEncontrado => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest,
        };
        return Problem(resultado.Mensaje, statusCode: estado);
    }
}
