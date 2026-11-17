using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IComunaService
{
    /// <summary>Lista las comunas ordenadas por nombre, con Providencia primero.</summary>
    Task<IReadOnlyList<ComunaDto>> ListarAsync(CancellationToken ct = default);
}
