using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

/// <summary>Vitrina inversa: búsqueda de talentos anónimos (PB_11, RF_04).</summary>
[ApiController]
[Route("api/talentos")]
[Authorize(Roles = Roles.Empresa)]
public class TalentosController : ControllerBase
{
    private readonly ITalentoService _talentos;

    public TalentosController(ITalentoService talentos)
    {
        _talentos = talentos;
    }

    /// <summary>
    /// Busca perfiles anónimos con filtros combinados y resultados paginados.
    /// Solo usuarios de empresas aprobadas por la OMIL.
    /// </summary>
    /// <response code="200">Página de talentos (código TAL, sin datos personales).</response>
    /// <response code="400">Filtros inválidos.</response>
    /// <response code="403">La empresa aún no está aprobada por la OMIL.</response>
    [HttpGet]
    [ProducesResponseType(typeof(PaginaDto<TalentoResumenDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> Buscar([FromQuery] FiltrosVitrinaDto filtros, CancellationToken ct) =>
        this.Responder(await _talentos.BuscarAsync(User.Id(), filtros, ct), Ok);

    /// <summary>Catálogo completo de competencias publicadas, para el filtro de la vitrina (T-03).</summary>
    /// <response code="200">Competencias sin repetir, en orden alfabético.</response>
    /// <response code="403">La empresa aún no está aprobada por la OMIL.</response>
    [HttpGet("competencias")]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> Competencias(CancellationToken ct) =>
        this.Responder(await _talentos.CompetenciasAsync(User.Id(), ct), Ok);

    /// <summary>
    /// Perfil resumido de un talento publicado (sin empleadores, descripciones ni cursos).
    /// El CV completo se entrega por la solicitud autorizada por la OMIL.
    /// </summary>
    /// <response code="200">Perfil resumido.</response>
    /// <response code="403">La empresa aún no está aprobada por la OMIL.</response>
    /// <response code="404">El código no existe o el talento ya no está en la vitrina.</response>
    [HttpGet("{codigo}")]
    [ProducesResponseType(typeof(TalentoResumenDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Obtener(string codigo, CancellationToken ct) =>
        this.Responder(await _talentos.ObtenerAsync(User.Id(), codigo, ct), Ok);
}
