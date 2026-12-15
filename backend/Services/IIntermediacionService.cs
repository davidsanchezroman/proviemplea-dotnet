using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IIntermediacionService
{
    Task<Resultado<IReadOnlyList<IntermediacionEmpresaDto>>> CrearEmpresaAsync(
        int usuarioId, CrearIntermediacionesEmpresaDto dto, CancellationToken ct = default);

    Task<Resultado<PaginaDto<IntermediacionEmpresaDto>>> ListarEmpresaAsync(
        int usuarioId, int pagina, int tamanoPagina, CancellationToken ct = default);

    /// <summary>La empresa registra su avance en un caso derivado; NoSeleccionado lo cierra (T-04).</summary>
    Task<Resultado<IntermediacionEmpresaDto>> CambiarEtapaEmpresaAsync(
        int usuarioId, int solicitudId, CambiarEtapaEmpresaDto dto, CancellationToken ct = default);

    /// <summary>Contacto del talento, si se compartió y el caso y la autorización siguen vigentes. Cada lectura se audita.</summary>
    Task<Resultado<ContactoTalentoDto>> ObtenerContactoEmpresaAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default);

    /// <summary>Notas privadas de la empresa sobre un caso propio (T-04).</summary>
    Task<Resultado<IReadOnlyList<NotaInternaDto>>> ListarNotasEmpresaAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default);

    Task<Resultado<NotaInternaDto>> AgregarNotaEmpresaAsync(
        int usuarioId, int solicitudId, CrearNotaInternaDto dto, CancellationToken ct = default);

    /// <summary>Conversación empresa ↔ OMIL del caso; al leerla se marcan los mensajes del otro rol (T-05).</summary>
    Task<Resultado<IReadOnlyList<MensajeIntermediacionDto>>> ListarMensajesEmpresaAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default);

    Task<Resultado<MensajeIntermediacionDto>> EnviarMensajeEmpresaAsync(
        int usuarioId, int solicitudId, EnviarMensajeIntermediacionDto dto, CancellationToken ct = default);

    Task<Resultado<IReadOnlyList<MensajeIntermediacionDto>>> ListarMensajesOmilAsync(
        int adminId, int solicitudId, CancellationToken ct = default);

    /// <summary>Mensaje OMIL → empresa; pasa por DetectorPii para no revelar al vecino.</summary>
    Task<Resultado<MensajeIntermediacionDto>> EnviarMensajeOmilAsync(
        int adminId, int solicitudId, EnviarMensajeIntermediacionDto dto, CancellationToken ct = default);

    Task<Resultado<PaginaDto<IntermediacionTalentoResumenDto>>> ListarTalentoAsync(
        int usuarioId, int pagina, int tamanoPagina, CancellationToken ct = default);

    Task<Resultado<IntermediacionTalentoDetalleDto>> ObtenerTalentoAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default);

    Task<Resultado<NotificacionesTalentoPaginaDto>> ListarNotificacionesTalentoAsync(
        int usuarioId, int pagina, int tamanoPagina, CancellationToken ct = default);

    Task<Resultado<bool>> MarcarNotificacionTalentoLeidaAsync(
        int usuarioId, long notificacionId, CancellationToken ct = default);

    Task<IntermediacionOmilPaginaDto> ListarOmilAsync(
        string? estado, bool soloInclusionLey21015, string? busqueda, int? empresaId,
        int pagina, int tamanoPagina, CancellationToken ct = default);

    /// <summary>Empresas que tienen al menos un caso, para filtrar la bandeja OMIL.</summary>
    Task<IReadOnlyList<EmpresaFiltroOmilDto>> ListarEmpresasConCasosAsync(CancellationToken ct = default);

    Task<Resultado<IntermediacionDetalleOmilDto>> ObtenerOmilAsync(
        int adminId, int solicitudId, CancellationToken ct = default);

    Task<Resultado<IntermediacionEstadoActualizadoDto>> CambiarEstadoAsync(
        int adminId, int solicitudId, CambiarEstadoIntermediacionDto dto, CancellationToken ct = default);

    /// <summary>Comparte el contacto en un caso ya derivado, si el talento autorizó después o volvió a autorizar.</summary>
    Task<Resultado<IntermediacionEstadoActualizadoDto>> CompartirContactoAsync(
        int adminId, int solicitudId, CancellationToken ct = default);

    Task<Resultado<BitacoraIntermediacionDto>> AgregarBitacoraAsync(
        int adminId, int solicitudId, AgregarBitacoraIntermediacionDto dto, CancellationToken ct = default);
}
