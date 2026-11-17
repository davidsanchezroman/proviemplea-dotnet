using ProviEmplea.Data;
using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public class HealthService : IHealthService
{
    private readonly ApplicationDbContext _db;
    private readonly ILogger<HealthService> _logger;

    public HealthService(ApplicationDbContext db, ILogger<HealthService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<HealthResponseDto> ObtenerEstadoAsync(CancellationToken cancellationToken = default)
    {
        bool bdDisponible;
        try
        {
            bdDisponible = await _db.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo verificar la conexión a la base de datos");
            bdDisponible = false;
        }

        if (!bdDisponible)
            _logger.LogWarning("Health check: la base de datos no está disponible");

        return bdDisponible
            ? new HealthResponseDto("Healthy", "API de ProviEmplea (OMIL Providencia) operativa", true, DateTime.UtcNow)
            : new HealthResponseDto("Unhealthy", "API operativa, pero sin conexión a la base de datos", false, DateTime.UtcNow);
    }
}
