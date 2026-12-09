using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IEstadisticasService
{
    /// <summary>Métricas agregadas de empleabilidad para el panel OMIL.</summary>
    /// <summary>Métricas; con desde/hasta, las de solicitudes se acotan a las creadas en ese rango.</summary>
    Task<EstadisticasEmpleabilidadDto> ObtenerAsync(DateOnly? desde = null, DateOnly? hasta = null, CancellationToken ct = default);
}
