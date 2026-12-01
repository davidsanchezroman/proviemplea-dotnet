using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface ISolicitudTalentoService
{
    Task<Resultado<IReadOnlyList<SolicitudTalentoDto>>> CrearAsync(
        int usuarioId, CrearSolicitudesTalentoDto dto, CancellationToken ct = default);
}
