using Microsoft.EntityFrameworkCore;
using ProviEmplea.Data;
using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public class ComunaService : IComunaService
{
    private readonly ApplicationDbContext _db;

    public ComunaService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<ComunaDto>> ListarAsync(CancellationToken ct = default) =>
        await _db.Comunas
            .AsNoTracking()
            .OrderByDescending(c => c.EsProvidencia)
            .ThenBy(c => c.Nombre)
            .Select(c => new ComunaDto(c.Id, c.Nombre, c.Region.Nombre, c.EsProvidencia))
            .ToListAsync(ct);
}
