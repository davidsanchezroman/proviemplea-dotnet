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

    /// <summary>Seguimiento de la OMIL: solicitudes por estado, de la más antigua a la más reciente.</summary>
    Task<PaginaDto<SolicitudTalentoAdminDto>> ListarAsync(
        string? estado, int pagina, int tamanoPagina, CancellationToken ct = default, int? empresaId = null);

    /// <summary>Solicitudes de la empresa del usuario, la más reciente primero (sin datos personales). Solo empresas aprobadas.</summary>
    Task<Resultado<PaginaDto<SolicitudTalentoAdminDto>>> ListarDeEmpresaAsync(
        int usuarioId, string? estado, int pagina, int tamanoPagina, CancellationToken ct = default);

    /// <summary>Detalle de una solicitud con su historial de etapas.</summary>
    Task<Resultado<SolicitudTalentoDetalleAdminDto>> ObtenerAsync(int solicitudId, CancellationToken ct = default);

    /// <summary>CV ciego para la empresa solicitante, solo con la solicitud en estado Autorizada.</summary>
    Task<Resultado<TalentoDto>> ObtenerCvCiegoAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default);
}
