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
    [ProducesResponseType(typeof(PaginaDto<TalentoDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> Buscar([FromQuery] FiltrosVitrinaDto filtros, CancellationToken ct) =>
        this.Responder(await _talentos.BuscarAsync(User.Id(), filtros, ct), Ok);
}
