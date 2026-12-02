using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IEstadisticasService
{
    /// <summary>Métricas agregadas de empleabilidad para el panel OMIL.</summary>
    Task<EstadisticasEmpleabilidadDto> ObtenerAsync(CancellationToken ct = default);
}
