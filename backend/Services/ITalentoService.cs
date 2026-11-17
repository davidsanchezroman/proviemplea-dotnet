using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface ITalentoService
{
    /// <summary>Busca en la vitrina anonimizada. Solo para usuarios de empresas aprobadas por la OMIL.</summary>
    Task<Resultado<PaginaDto<TalentoDto>>> BuscarAsync(int usuarioId, FiltrosVitrinaDto filtros, CancellationToken ct = default);
}
