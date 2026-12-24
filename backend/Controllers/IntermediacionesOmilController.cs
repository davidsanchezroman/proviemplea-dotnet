using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

/// <summary>Bandeja de gestión y seguimiento interno de intermediaciones OMIL.</summary>
[ApiController]
[Route("api/omil/intermediaciones")]
[Authorize(Roles = Roles.AdminOmil)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public sealed class IntermediacionesOmilController : ControllerBase
{
    private readonly IIntermediacionService _intermediacion;

    public IntermediacionesOmilController(IIntermediacionService intermediacion) =>
        _intermediacion = intermediacion;

    /// <summary>Lista y filtra solicitudes (estado, inclusión, texto, empresa); los KPIs se calculan sobre toda la bandeja.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IntermediacionOmilPaginaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> Listar(
        [FromQuery, AllowedValues(
            "NuevaSolicitud", "EnGestion", "DerivadoEmpresa", "Colocado", "CerradoSinColocacion",
            ErrorMessage = "Estado no válido.")]
        string? estado = null,
        [FromQuery] bool soloInclusionLey21015 = false,
        [FromQuery, StringLength(100, ErrorMessage = "La búsqueda admite hasta 100 caracteres.")] string? busqueda = null,
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La empresa indicada no es válida.")] int? empresaId = null,
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La página debe ser 1 o mayor.")] int pagina = 1,
        [FromQuery, Range(1, 50, ErrorMessage = "El tamaño de página debe estar entre 1 y 50.")] int tamanoPagina = 20,
        CancellationToken ct = default) =>
        Ok(await _intermediacion.ListarOmilAsync(
            estado, soloInclusionLey21015, busqueda, empresaId, pagina, tamanoPagina, ct));

    /// <summary>Empresas con casos, para el filtro de la bandeja (sin datos de personas, T-08).</summary>
    [HttpGet("empresas")]
    [ProducesResponseType(typeof(IReadOnlyList<EmpresaFiltroOmilDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult> Empresas(CancellationToken ct) =>
        Ok(await _intermediacion.ListarEmpresasConCasosAsync(ct));

    /// <summary>Consulta el caso 360° y registra el acceso OMIL a la identidad del talento.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(IntermediacionDetalleOmilDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Obtener(int id, CancellationToken ct) =>
        Responder(await _intermediacion.ObtenerOmilAsync(User.Id(), id, ct));

    /// <summary>Cambia el estado de una solicitud y agrega el evento a la bitácora inmutable.</summary>
    [HttpPatch("{id:int}/estado")]
    [ProducesResponseType(typeof(IntermediacionEstadoActualizadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> CambiarEstado(
        int id, [FromBody] CambiarEstadoIntermediacionDto dto, CancellationToken ct) =>
        Responder(await _intermediacion.CambiarEstadoAsync(User.Id(), id, dto, ct));

    /// <summary>Comparte el contacto del talento con la empresa en un caso que ya está derivado.</summary>
    /// <response code="409">El caso no está derivado, ya se compartió, o el talento no autoriza o no tiene contacto.</response>
    [HttpPost("{id:int}/contacto")]
    [ProducesResponseType(typeof(IntermediacionEstadoActualizadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> CompartirContacto(int id, CancellationToken ct) =>
        Responder(await _intermediacion.CompartirContactoAsync(User.Id(), id, ct));

    /// <summary>Agrega una nota cronológica de gestión sin editar eventos anteriores.</summary>
    [HttpPost("{id:int}/bitacora")]
    [ProducesResponseType(typeof(BitacoraIntermediacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> AgregarBitacora(
        int id, [FromBody] AgregarBitacoraIntermediacionDto dto, CancellationToken ct)
    {
        var resultado = await _intermediacion.AgregarBitacoraAsync(User.Id(), id, dto, ct);
        return resultado.Exito
            ? CreatedAtAction(nameof(Obtener), new { id }, resultado.Valor)
            : ResponderError(resultado.Error!.Value, resultado.Campo, resultado.Mensaje);
    }

    /// <summary>Conversación con la empresa del caso; marca como leídos los mensajes de la empresa (T-05).</summary>
    [HttpGet("{id:int}/mensajes")]
    [ProducesResponseType(typeof(IReadOnlyList<MensajeIntermediacionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ListarMensajes(int id, CancellationToken ct) =>
        Responder(await _intermediacion.ListarMensajesOmilAsync(User.Id(), id, ct));

    /// <summary>Envía un mensaje a la empresa; se rechaza si contiene datos del vecino (DetectorPii).</summary>
    [HttpPost("{id:int}/mensajes")]
    [ProducesResponseType(typeof(MensajeIntermediacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> EnviarMensaje(int id, [FromBody] EnviarMensajeIntermediacionDto dto, CancellationToken ct)
    {
        var resultado = await _intermediacion.EnviarMensajeOmilAsync(User.Id(), id, dto, ct);
        return resultado.Exito
            ? StatusCode(StatusCodes.Status201Created, resultado.Valor)
            : ResponderError(resultado.Error!.Value, resultado.Campo, resultado.Mensaje);
    }

    private ActionResult Responder<T>(Resultado<T> resultado)
    {
        if (resultado.Exito) return Ok(resultado.Valor);
        return ResponderError(resultado.Error!.Value, resultado.Campo, resultado.Mensaje);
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
            TipoError.NoEncontrado => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest,
        };
        return Problem(mensaje, statusCode: status);
    }
}
