using Microsoft.AspNetCore.Mvc;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    private readonly IHealthService _healthService;

    public HealthController(IHealthService healthService)
    {
        _healthService = healthService;
    }

    /// <summary>Devuelve 200 si la API y la base de datos responden; 503 si la base no está disponible.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(HealthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HealthResponseDto), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<HealthResponseDto>> Get(CancellationToken cancellationToken)
    {
        var estado = await _healthService.ObtenerEstadoAsync(cancellationToken);
        return estado.BaseDeDatosDisponible
            ? Ok(estado)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, estado);
    }
}
