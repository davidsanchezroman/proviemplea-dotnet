using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface ITalentoService
{
    /// <summary>Busca en la vitrina anonimizada. Solo para usuarios de empresas aprobadas por la OMIL.</summary>
    Task<Resultado<PaginaDto<TalentoResumenDto>>> BuscarAsync(int usuarioId, FiltrosVitrinaDto filtros, CancellationToken ct = default);

    /// <summary>Perfil resumido de un talento por su código. Mismas reglas de acceso que la búsqueda.</summary>
    Task<Resultado<TalentoResumenDto>> ObtenerAsync(int usuarioId, string codigoTalento, CancellationToken ct = default);

    /// <summary>
    /// Todas las competencias de los perfiles publicados, sin repetir y en orden alfabético, para el filtro
    /// de la vitrina (no depende de la página de resultados). Mismas reglas de acceso que la búsqueda.
    /// </summary>
    Task<Resultado<IReadOnlyList<string>>> CompetenciasAsync(int usuarioId, CancellationToken ct = default);
}
