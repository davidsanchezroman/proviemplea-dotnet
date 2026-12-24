using Microsoft.AspNetCore.Mvc;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ComunasController : ControllerBase
{
    private readonly IComunaService _comunaService;

    public ComunasController(IComunaService comunaService)
    {
        _comunaService = comunaService;
    }

    /// <summary>Catálogo de comunas para el formulario de registro (Providencia primero).</summary>
    [HttpGet]
    [ResponseCache(Duration = 3600)]
    [ProducesResponseType(typeof(IReadOnlyList<ComunaDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ComunaDto>>> Listar(CancellationToken ct) =>
        Ok(await _comunaService.ListarAsync(ct));
}
