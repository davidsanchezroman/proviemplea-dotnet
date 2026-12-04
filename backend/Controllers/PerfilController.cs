using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

/// <summary>
/// CV ciego del vecino autenticado. El id sale del token, nunca de la URL:
/// un vecino no puede leer ni modificar el perfil de otro.
/// </summary>
[ApiController]
[Route("api/vecinos/me/perfil")]
[Authorize(Roles = Roles.Vecino)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class PerfilController : ControllerBase
{
    private readonly IPerfilService _perfilService;
    private readonly IAntecedentesService _antecedentesService;

    public PerfilController(IPerfilService perfilService, IAntecedentesService antecedentesService)
    {
        _perfilService = perfilService;
        _antecedentesService = antecedentesService;
    }

    /// <summary>Obtiene el perfil profesional del vecino autenticado.</summary>
    /// <response code="404">El vecino aún no crea su perfil.</response>
    [HttpGet]
    [ProducesResponseType(typeof(PerfilProfesionalRespuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PerfilProfesionalRespuestaDto>> Obtener(CancellationToken ct)
    {
        var perfil = await _perfilService.ObtenerAsync(User.Id(), ct);
        return perfil is null
            ? Problem("Aún no has creado tu perfil profesional.", statusCode: StatusCodes.Status404NotFound)
            : Ok(perfil);
    }

    /// <summary>Crea o actualiza el perfil profesional (CV ciego) del vecino autenticado.</summary>
    /// <response code="201">Perfil creado.</response>
    /// <response code="200">Perfil actualizado.</response>
    /// <response code="400">Datos inválidos o con información personal.</response>
    [HttpPut]
    [ProducesResponseType(typeof(PerfilProfesionalRespuestaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(PerfilProfesionalRespuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PerfilProfesionalRespuestaDto>> Guardar([FromBody] PerfilProfesionalDto dto, CancellationToken ct)
    {
        var resultado = await _perfilService.GuardarAsync(User.Id(), dto, ct);

        if (resultado.UsuarioNoHabilitado)
            return Problem("Tu cuenta no está habilitada para crear un perfil.", statusCode: StatusCodes.Status403Forbidden);

        if (resultado.ErroresValidacion is not null)
        {
            foreach (var (campo, mensajes) in resultado.ErroresValidacion)
                foreach (var mensaje in mensajes)
                    ModelState.AddModelError(campo, mensaje);
            return ValidationProblem(ModelState);
        }

        return resultado.Creado
            ? StatusCode(StatusCodes.Status201Created, resultado.Perfil)
            : Ok(resultado.Perfil);
    }

    /// <summary>
    /// Vuelve a publicar el perfil en la vitrina después de un proceso que terminó en contratación
    /// (RF_08). Solo acepta <c>{"disponible": true}</c>: la contratación la registra la OMIL.
    /// </summary>
    /// <response code="400">Se pidió marcarse como no disponible.</response>
    /// <response code="404">El vecino aún no crea su perfil.</response>
    [HttpPatch("disponibilidad")]
    [ProducesResponseType(typeof(DisponibilidadPerfilDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DisponibilidadPerfilDto>> CambiarDisponibilidad(
        [FromBody] CambiarDisponibilidadDto dto, CancellationToken ct) =>
        this.Responder(await _perfilService.CambiarDisponibilidadAsync(User.Id(), dto.Disponible!.Value, ct), Ok);

    /// <summary>Lista los estudios del vecino autenticado, incluidos los datos privados de institución.</summary>
    [HttpGet("estudios")]
    public async Task<ActionResult<IReadOnlyList<AntecedenteEducacionalRespuestaDto>>> ListarEstudios(CancellationToken ct) =>
        this.Responder(await _antecedentesService.ListarEstudiosAsync(User.Id(), ct), Ok);

    /// <summary>Agrega un estudio al historial del vecino autenticado.</summary>
    [HttpPost("estudios")]
    public async Task<ActionResult<AntecedenteEducacionalRespuestaDto>> CrearEstudio([FromBody] AntecedenteEducacionalDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentesService.CrearEstudioAsync(User.Id(), dto, ct),
            estudio => CreatedAtAction(nameof(ListarEstudios), estudio));

    /// <summary>Actualiza un estudio que pertenece al vecino autenticado.</summary>
    [HttpPut("estudios/{id:int}")]
    public async Task<ActionResult<AntecedenteEducacionalRespuestaDto>> ActualizarEstudio(
        int id, [FromBody] AntecedenteEducacionalDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentesService.ActualizarEstudioAsync(User.Id(), id, dto, ct), Ok);

    /// <summary>Elimina un estudio que pertenece al vecino autenticado.</summary>
    [HttpDelete("estudios/{id:int}")]
    public async Task<ActionResult> EliminarEstudio(int id, CancellationToken ct) =>
        this.Responder(await _antecedentesService.EliminarEstudioAsync(User.Id(), id, ct), _ => NoContent());

    /// <summary>Lista las experiencias laborales del vecino autenticado que integran su CV ciego.</summary>
    [HttpGet("experiencias")]
    public async Task<ActionResult<IReadOnlyList<ExperienciaLaboralRespuestaDto>>> ListarExperiencias(CancellationToken ct) =>
        this.Responder(await _antecedentesService.ListarExperienciasAsync(User.Id(), ct), Ok);

    /// <summary>Agrega una experiencia laboral al historial del vecino autenticado.</summary>
    [HttpPost("experiencias")]
    public async Task<ActionResult<ExperienciaLaboralRespuestaDto>> CrearExperiencia([FromBody] ExperienciaLaboralDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentesService.CrearExperienciaAsync(User.Id(), dto, ct),
            experiencia => CreatedAtAction(nameof(ListarExperiencias), experiencia));

    /// <summary>Actualiza una experiencia que pertenece al vecino autenticado.</summary>
    [HttpPut("experiencias/{id:int}")]
    public async Task<ActionResult<ExperienciaLaboralRespuestaDto>> ActualizarExperiencia(
        int id, [FromBody] ExperienciaLaboralDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentesService.ActualizarExperienciaAsync(User.Id(), id, dto, ct), Ok);

    /// <summary>Elimina una experiencia que pertenece al vecino autenticado.</summary>
    [HttpDelete("experiencias/{id:int}")]
    public async Task<ActionResult> EliminarExperiencia(int id, CancellationToken ct) =>
        this.Responder(await _antecedentesService.EliminarExperienciaAsync(User.Id(), id, ct), _ => NoContent());

    /// <summary>Lista los cursos complementarios del vecino autenticado.</summary>
    [HttpGet("cursos")]
    public async Task<ActionResult<IReadOnlyList<CursoComplementarioRespuestaDto>>> ListarCursos(CancellationToken ct) =>
        this.Responder(await _antecedentesService.ListarCursosAsync(User.Id(), ct), Ok);

    /// <summary>Agrega un curso complementario al CV ciego.</summary>
    [HttpPost("cursos")]
    public async Task<ActionResult<CursoComplementarioRespuestaDto>> CrearCurso(
        [FromBody] CursoComplementarioDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentesService.CrearCursoAsync(User.Id(), dto, ct),
            curso => CreatedAtAction(nameof(ListarCursos), curso));

    /// <summary>Actualiza un curso que pertenece al vecino autenticado.</summary>
    [HttpPut("cursos/{id:int}")]
    public async Task<ActionResult<CursoComplementarioRespuestaDto>> ActualizarCurso(
        int id, [FromBody] CursoComplementarioDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentesService.ActualizarCursoAsync(User.Id(), id, dto, ct), Ok);

    /// <summary>Elimina un curso que pertenece al vecino autenticado.</summary>
    [HttpDelete("cursos/{id:int}")]
    public async Task<ActionResult> EliminarCurso(int id, CancellationToken ct) =>
        this.Responder(await _antecedentesService.EliminarCursoAsync(User.Id(), id, ct), _ => NoContent());
}
