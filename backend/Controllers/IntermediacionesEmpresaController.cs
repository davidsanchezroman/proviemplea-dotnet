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
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La página debe ser 1 o mayor.")] int pagina = 1,
        [FromQuery, Range(1, 50, ErrorMessage = "El tamaño de página debe estar entre 1 y 50.")] int tamanoPagina = 20,
        CancellationToken ct = default)
    {
        var resultado = await _intermediacion.ListarEmpresaAsync(User.Id(), pagina, tamanoPagina, ct);
        return resultado.Exito
            ? Ok(resultado.Valor)
            : ResponderError(resultado.Error!.Value, resultado.Campo, resultado.Mensaje);
    }

    /// <summary>Registra el avance de la empresa en un caso derivado (T-04).</summary>
    /// <response code="400">Etapa inválida o descarte sin motivo de al menos 10 caracteres.</response>
    /// <response code="404">La solicitud no es de la empresa.</response>
    /// <response code="409">El caso no está derivado a la empresa, ya terminó o cambió en paralelo.</response>
    [HttpPatch("{id:int}/etapa")]
    [ProducesResponseType(typeof(IntermediacionEmpresaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> CambiarEtapa(int id, [FromBody] CambiarEtapaEmpresaDto dto, CancellationToken ct) =>
        this.Responder(await _intermediacion.CambiarEtapaEmpresaAsync(User.Id(), id, dto, ct), Ok);

    /// <summary>Contacto del talento que la OMIL compartió al derivar; cada consulta queda registrada.</summary>
    /// <response code="403">No se compartió, el caso terminó o el talento retiró su autorización.</response>
    /// <response code="404">La solicitud no es de la empresa.</response>
    [HttpGet("{id:int}/contacto")]
    [ProducesResponseType(typeof(ContactoTalentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ObtenerContacto(int id, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return this.Responder(await _intermediacion.ObtenerContactoEmpresaAsync(User.Id(), id, ct), Ok);
    }

    /// <summary>Notas privadas de la empresa sobre el caso (no las ven la OMIL ni el vecino).</summary>
    [HttpGet("{id:int}/notas")]
    [ProducesResponseType(typeof(IReadOnlyList<NotaInternaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ListarNotas(int id, CancellationToken ct) =>
        this.Responder(await _intermediacion.ListarNotasEmpresaAsync(User.Id(), id, ct), Ok);

    /// <summary>Agrega una nota privada al caso.</summary>
    [HttpPost("{id:int}/notas")]
    [ProducesResponseType(typeof(NotaInternaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> AgregarNota(int id, [FromBody] CrearNotaInternaDto dto, CancellationToken ct) =>
        this.Responder(await _intermediacion.AgregarNotaEmpresaAsync(User.Id(), id, dto, ct),
            nota => StatusCode(StatusCodes.Status201Created, nota));

    /// <summary>Conversación con la OMIL sobre el caso; marca como leídos los mensajes de la OMIL (T-05).</summary>
    [HttpGet("{id:int}/mensajes")]
    [ProducesResponseType(typeof(IReadOnlyList<MensajeIntermediacionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ListarMensajes(int id, CancellationToken ct) =>
        this.Responder(await _intermediacion.ListarMensajesEmpresaAsync(User.Id(), id, ct), Ok);

    /// <summary>Envía un mensaje a la OMIL sobre un caso abierto.</summary>
    [HttpPost("{id:int}/mensajes")]
    [ProducesResponseType(typeof(MensajeIntermediacionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> EnviarMensaje(int id, [FromBody] EnviarMensajeIntermediacionDto dto, CancellationToken ct) =>
        this.Responder(await _intermediacion.EnviarMensajeEmpresaAsync(User.Id(), id, dto, ct),
            m => StatusCode(StatusCodes.Status201Created, m));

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
