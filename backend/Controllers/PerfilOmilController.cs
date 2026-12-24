using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

/// <summary>
/// CV del vecino editado por la OMIL en una atención presencial (T-06), para quienes no usan medios
/// digitales. Mismos datos y reglas que <see cref="PerfilController"/>; cada operación queda auditada a
/// nombre del ejecutivo. Exige cuenta activa y consentimiento de datos personales vigente; la marca
/// Ley 21.015 exige además su consentimiento propio, que la OMIL no puede dar por el vecino.
/// </summary>
[ApiController]
[Route("api/admin/vecinos/{vecinoId:int}/perfil")]
[Authorize(Roles = Roles.AdminOmil)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
public class PerfilOmilController : ControllerBase, IAsyncActionFilter
{
    private readonly IPerfilService _perfil;
    private readonly IAntecedentesService _antecedentes;

    public PerfilOmilController(IPerfilService perfil, IAntecedentesService antecedentes)
    {
        _perfil = perfil;
        _antecedentes = antecedentes;
    }

    /// <summary>Revisa el acceso antes de cada acción, para que ninguna lo omita.</summary>
    [NonAction]
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var vecinoId = (int)context.ActionArguments["vecinoId"]!;
        var acceso = await _perfil.VerificarAccesoOmilAsync(vecinoId, HttpContext.RequestAborted);
        if (acceso.Exito) await next();
        else context.Result = this.Responder(acceso, _ => NoContent());
    }

    /// <summary>Perfil profesional del vecino.</summary>
    /// <response code="404">El vecino no existe o aún no tiene perfil.</response>
    [HttpGet]
    [ProducesResponseType(typeof(PerfilProfesionalRespuestaDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> Obtener(int vecinoId, CancellationToken ct)
    {
        var perfil = await _perfil.ObtenerAsync(vecinoId, ct, User.Id());
        return perfil is null
            ? Problem("El vecino aún no tiene perfil profesional.", statusCode: StatusCodes.Status404NotFound)
            : Ok(perfil);
    }

    /// <summary>Crea o actualiza el perfil profesional del vecino.</summary>
    /// <response code="201">Perfil creado.</response>
    /// <response code="200">Perfil actualizado.</response>
    /// <response code="400">Datos inválidos, con información personal, o marca Ley 21.015 sin autorización.</response>
    [HttpPut]
    [ProducesResponseType(typeof(PerfilProfesionalRespuestaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(PerfilProfesionalRespuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> Guardar(int vecinoId, [FromBody] PerfilProfesionalDto dto, CancellationToken ct) =>
        this.ResponderPerfil(await _perfil.GuardarAsync(vecinoId, dto, ct, User.Id()));

    /// <summary>Vuelve a publicar en la vitrina a un vecino colocado que busca empleo otra vez.</summary>
    [HttpPatch("disponibilidad")]
    [ProducesResponseType(typeof(DisponibilidadPerfilDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> CambiarDisponibilidad(int vecinoId, [FromBody] CambiarDisponibilidadDto dto, CancellationToken ct) =>
        this.Responder(await _perfil.CambiarDisponibilidadAsync(vecinoId, dto.Disponible!.Value, ct, User.Id()), Ok);

    /// <summary>Estudios del vecino.</summary>
    [HttpGet("estudios")]
    public async Task<ActionResult> ListarEstudios(int vecinoId, CancellationToken ct) =>
        this.Responder(await _antecedentes.ListarEstudiosAsync(vecinoId, ct, User.Id()), Ok);

    /// <summary>Agrega un estudio.</summary>
    [HttpPost("estudios")]
    [ProducesResponseType(typeof(AntecedenteEducacionalRespuestaDto), StatusCodes.Status201Created)]
    public async Task<ActionResult> CrearEstudio(int vecinoId, [FromBody] AntecedenteEducacionalDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentes.CrearEstudioAsync(vecinoId, dto, ct, User.Id()), Creado);

    /// <summary>Corrige un estudio.</summary>
    [HttpPut("estudios/{id:int}")]
    public async Task<ActionResult> ActualizarEstudio(int vecinoId, int id, [FromBody] AntecedenteEducacionalDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentes.ActualizarEstudioAsync(vecinoId, id, dto, ct, User.Id()), Ok);

    /// <summary>Elimina un estudio.</summary>
    [HttpDelete("estudios/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> EliminarEstudio(int vecinoId, int id, CancellationToken ct) =>
        this.Responder(await _antecedentes.EliminarEstudioAsync(vecinoId, id, ct, User.Id()), _ => NoContent());

    /// <summary>Experiencias laborales del vecino.</summary>
    [HttpGet("experiencias")]
    public async Task<ActionResult> ListarExperiencias(int vecinoId, CancellationToken ct) =>
        this.Responder(await _antecedentes.ListarExperienciasAsync(vecinoId, ct, User.Id()), Ok);

    /// <summary>Agrega una experiencia laboral.</summary>
    [HttpPost("experiencias")]
    [ProducesResponseType(typeof(ExperienciaLaboralRespuestaDto), StatusCodes.Status201Created)]
    public async Task<ActionResult> CrearExperiencia(int vecinoId, [FromBody] ExperienciaLaboralDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentes.CrearExperienciaAsync(vecinoId, dto, ct, User.Id()), Creado);

    /// <summary>Corrige una experiencia laboral.</summary>
    [HttpPut("experiencias/{id:int}")]
    public async Task<ActionResult> ActualizarExperiencia(int vecinoId, int id, [FromBody] ExperienciaLaboralDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentes.ActualizarExperienciaAsync(vecinoId, id, dto, ct, User.Id()), Ok);

    /// <summary>Elimina una experiencia laboral.</summary>
    [HttpDelete("experiencias/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> EliminarExperiencia(int vecinoId, int id, CancellationToken ct) =>
        this.Responder(await _antecedentes.EliminarExperienciaAsync(vecinoId, id, ct, User.Id()), _ => NoContent());

    /// <summary>Cursos complementarios del vecino.</summary>
    [HttpGet("cursos")]
    public async Task<ActionResult> ListarCursos(int vecinoId, CancellationToken ct) =>
        this.Responder(await _antecedentes.ListarCursosAsync(vecinoId, ct, User.Id()), Ok);

    /// <summary>Agrega un curso complementario.</summary>
    [HttpPost("cursos")]
    [ProducesResponseType(typeof(CursoComplementarioRespuestaDto), StatusCodes.Status201Created)]
    public async Task<ActionResult> CrearCurso(int vecinoId, [FromBody] CursoComplementarioDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentes.CrearCursoAsync(vecinoId, dto, ct, User.Id()), Creado);

    /// <summary>Corrige un curso complementario.</summary>
    [HttpPut("cursos/{id:int}")]
    public async Task<ActionResult> ActualizarCurso(int vecinoId, int id, [FromBody] CursoComplementarioDto dto, CancellationToken ct) =>
        this.Responder(await _antecedentes.ActualizarCursoAsync(vecinoId, id, dto, ct, User.Id()), Ok);

    /// <summary>Elimina un curso complementario.</summary>
    [HttpDelete("cursos/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<ActionResult> EliminarCurso(int vecinoId, int id, CancellationToken ct) =>
        this.Responder(await _antecedentes.EliminarCursoAsync(vecinoId, id, ct, User.Id()), _ => NoContent());

    private ActionResult Creado<T>(T valor) => StatusCode(StatusCodes.Status201Created, valor);
}
