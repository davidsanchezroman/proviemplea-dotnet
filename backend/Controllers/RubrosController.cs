using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Data;
using ProviEmplea.DTOs;

namespace ProviEmplea.Controllers;

[ApiController]
[Route("api/[controller]")]
public class RubrosController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public RubrosController(ApplicationDbContext db)
    {
        _db = db;
    }

    /// <summary>Catálogo de rubros para el registro de empresas ("Otro" al final).</summary>
    [HttpGet]
    [ResponseCache(Duration = 3600)]
    [ProducesResponseType(typeof(IReadOnlyList<RubroDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<RubroDto>>> Listar(CancellationToken ct) =>
        Ok(await _db.CategoriasEmpleo.AsNoTracking()
            .OrderBy(c => c.Nombre == "Otro").ThenBy(c => c.Nombre)
            .Select(c => new RubroDto(c.Id, c.Nombre, c.Descripcion))
            .ToListAsync(ct));
}
