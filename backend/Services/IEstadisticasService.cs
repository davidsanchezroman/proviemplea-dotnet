using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IEstadisticasService
{
    /// <summary>Métricas agregadas de empleabilidad para el panel OMIL; con desde/hasta, las de solicitudes se acotan a las creadas en ese rango.</summary>
    Task<EstadisticasEmpleabilidadDto> ObtenerAsync(DateOnly? desde = null, DateOnly? hasta = null, CancellationToken ct = default);

    /// <summary>Reporte Excel de gestión (T-10) sin datos personales; registra la descarga en la auditoría.</summary>
    Task<byte[]> GenerarExcelAsync(int adminId, DateOnly? desde, DateOnly? hasta, CancellationToken ct = default);
}
