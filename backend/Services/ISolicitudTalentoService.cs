using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface ISolicitudTalentoService
{
    Task<Resultado<IReadOnlyList<SolicitudTalentoDto>>> CrearAsync(
        int usuarioId, CrearSolicitudesTalentoDto dto, CancellationToken ct = default);

    Task<Resultado<SolicitudTalentoAutorizadaDto>> AutorizarAsync(
        int adminId, int solicitudId, CancellationToken ct = default);

    Task<Resultado<ContactoTalentoDto>> ObtenerContactoAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default);
}
