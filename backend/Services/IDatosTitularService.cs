using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IDatosTitularService
{
    Task<Resultado<DatosTitularDto>> ObtenerAsync(int usuarioId, CancellationToken ct = default);
    Task<Resultado<DatosTitularDto>> ActualizarAsync(
        int usuarioId, ActualizarDatosTitularDto dto, CancellationToken ct = default);
    Task<Resultado<ExportacionTitularDto>> ExportarAsync(int usuarioId, CancellationToken ct = default);
    /// <summary>La OMIL corrige nombre, teléfono, dirección o comuna de un vecino (T-06).</summary>
    Task<Resultado<bool>> RectificarPorOmilAsync(int adminId, int vecinoId, RectificarVecinoDto dto, CancellationToken ct = default);
    Task<Resultado<bool>> CambiarContrasenaAsync(int usuarioId, CambiarContrasenaDto dto, CancellationToken ct = default);
}
