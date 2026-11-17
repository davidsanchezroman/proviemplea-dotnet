using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IHealthService
{
    Task<HealthResponseDto> ObtenerEstadoAsync(CancellationToken cancellationToken = default);
}
