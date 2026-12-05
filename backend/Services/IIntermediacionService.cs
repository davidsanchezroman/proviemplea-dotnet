using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IIntermediacionService
{
    Task<Resultado<IReadOnlyList<IntermediacionEmpresaDto>>> CrearEmpresaAsync(
        int usuarioId, CrearIntermediacionesEmpresaDto dto, CancellationToken ct = default);

    Task<Resultado<PaginaDto<IntermediacionEmpresaDto>>> ListarEmpresaAsync(
        int usuarioId, int pagina, int tamanoPagina, CancellationToken ct = default);

    Task<Resultado<PaginaDto<IntermediacionTalentoResumenDto>>> ListarTalentoAsync(
        int usuarioId, int pagina, int tamanoPagina, CancellationToken ct = default);

    Task<Resultado<IntermediacionTalentoDetalleDto>> ObtenerTalentoAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default);

    Task<Resultado<NotificacionesTalentoPaginaDto>> ListarNotificacionesTalentoAsync(
        int usuarioId, int pagina, int tamanoPagina, CancellationToken ct = default);

    Task<Resultado<bool>> MarcarNotificacionTalentoLeidaAsync(
        int usuarioId, long notificacionId, CancellationToken ct = default);

    Task<IntermediacionOmilPaginaDto> ListarOmilAsync(
        string? estado, bool soloInclusionLey21015, string? busqueda,
        int pagina, int tamanoPagina, CancellationToken ct = default);

    Task<Resultado<IntermediacionDetalleOmilDto>> ObtenerOmilAsync(
        int adminId, int solicitudId, CancellationToken ct = default);

    Task<Resultado<IntermediacionEstadoActualizadoDto>> CambiarEstadoAsync(
        int adminId, int solicitudId, CambiarEstadoIntermediacionDto dto, CancellationToken ct = default);

    Task<Resultado<BitacoraIntermediacionDto>> AgregarBitacoraAsync(
        int adminId, int solicitudId, AgregarBitacoraIntermediacionDto dto, CancellationToken ct = default);
}
