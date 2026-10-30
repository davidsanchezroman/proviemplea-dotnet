using Microsoft.AspNetCore.Mvc;

namespace ProviEmplea.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public IActionResult Ping()
    {
        return Ok(new 
        { 
            status = "Healthy", 
            message = "API de ProviEmplea (OMIL Providencia) operativa al 100%", 
            timestamp = DateTime.UtcNow 
        });
    }
}