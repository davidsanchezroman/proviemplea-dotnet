using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface ISolicitudTalentoService
{
    Task<Resultado<IReadOnlyList<SolicitudTalentoDto>>> CrearAsync(
        int usuarioId, CrearSolicitudesTalentoDto dto, CancellationToken ct = default);

    Task<Resultado<SolicitudTalentoAutorizadaDto>> AutorizarAsync(
        int adminId, int solicitudId, CancellationToken ct = default);

    /// <summary>Registra una etapa del proceso (solo OMIL). Al contratar, el perfil sale de la
    /// vitrina y se cierran las demás solicitudes activas del mismo talento.</summary>
    Task<Resultado<SolicitudTalentoEtapaDto>> CambiarEtapaAsync(
        int adminId, int solicitudId, CambiarEtapaSolicitudDto dto, CancellationToken ct = default);

    Task<Resultado<ContactoTalentoDto>> ObtenerContactoAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default);
}
