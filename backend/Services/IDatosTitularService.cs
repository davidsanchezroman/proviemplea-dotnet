using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IDatosTitularService
{
    Task<Resultado<DatosTitularDto>> ObtenerAsync(int usuarioId, CancellationToken ct = default);
    Task<Resultado<DatosTitularDto>> ActualizarAsync(
        int usuarioId, ActualizarDatosTitularDto dto, CancellationToken ct = default);
    Task<Resultado<ExportacionTitularDto>> ExportarAsync(int usuarioId, CancellationToken ct = default);
}
