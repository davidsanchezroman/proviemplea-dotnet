using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface ISolicitudAnonimizacionService
{
    Task<Resultado<SolicitudAnonimizacionDto>> SolicitarAsync(int usuarioId, string rol, CancellationToken ct = default);
    Task<IReadOnlyList<SolicitudAnonimizacionAdminDto>> ListarPendientesAsync(int adminId, CancellationToken ct = default);
    Task<Resultado<SolicitudAnonimizacionDto>> ResolverAsync(
        int adminId, int solicitudId, ResolverAnonimizacionDto dto, CancellationToken ct = default);
}
