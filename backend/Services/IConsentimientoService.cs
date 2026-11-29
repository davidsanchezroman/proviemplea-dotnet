using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IConsentimientoService
{
    Task<IReadOnlyList<EstadoConsentimientoDto>> ObtenerAsync(
        int usuarioId, string rol, CancellationToken ct = default);
    Task<IReadOnlyList<ConsentimientoHistorialDto>> HistorialAsync(
        int usuarioId, string rol, CancellationToken ct = default);
    Task<Resultado<EstadoConsentimientoDto>> ActualizarAsync(
        int usuarioId, string rol, string tipo, bool aceptado, CancellationToken ct = default);
    Task<bool> TieneAceptacionAsync(int usuarioId, string tipo, CancellationToken ct = default);
}
