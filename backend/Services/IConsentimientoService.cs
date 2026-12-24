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
    /// <summary>
    /// Registra la decisión firmada en la oficina sobre compartir el contacto. Solo para quien no tiene
    /// clave propia: los demás deciden en su cuenta y la OMIL no puede reemplazar esa decisión.
    /// </summary>
    Task<Resultado<EstadoConsentimientoDto>> RegistrarContactoPresencialAsync(
        int adminId, int vecinoId, AutorizacionContactoPresencialDto dto, CancellationToken ct = default);
    Task<bool> TieneAceptacionAsync(int usuarioId, string tipo, CancellationToken ct = default);
}
