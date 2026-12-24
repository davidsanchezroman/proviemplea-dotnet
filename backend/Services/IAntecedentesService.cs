using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

/// <summary>
/// Estudios, experiencias y cursos del vecino. <c>adminId</c> es el ejecutivo OMIL que actúa en una
/// atención presencial (T-06): la auditoría lo registra como autor en lugar del vecino.
/// </summary>
public interface IAntecedentesService
{
    Task<Resultado<IReadOnlyList<AntecedenteEducacionalRespuestaDto>>> ListarEstudiosAsync(int usuarioId, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<AntecedenteEducacionalRespuestaDto>> CrearEstudioAsync(int usuarioId, AntecedenteEducacionalDto dto, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<AntecedenteEducacionalRespuestaDto>> ActualizarEstudioAsync(int usuarioId, int id, AntecedenteEducacionalDto dto, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<bool>> EliminarEstudioAsync(int usuarioId, int id, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<IReadOnlyList<ExperienciaLaboralRespuestaDto>>> ListarExperienciasAsync(int usuarioId, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<ExperienciaLaboralRespuestaDto>> CrearExperienciaAsync(int usuarioId, ExperienciaLaboralDto dto, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<ExperienciaLaboralRespuestaDto>> ActualizarExperienciaAsync(int usuarioId, int id, ExperienciaLaboralDto dto, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<bool>> EliminarExperienciaAsync(int usuarioId, int id, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<IReadOnlyList<CursoComplementarioRespuestaDto>>> ListarCursosAsync(int usuarioId, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<CursoComplementarioRespuestaDto>> CrearCursoAsync(int usuarioId, CursoComplementarioDto dto, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<CursoComplementarioRespuestaDto>> ActualizarCursoAsync(int usuarioId, int id, CursoComplementarioDto dto, CancellationToken ct = default, int? adminId = null);
    Task<Resultado<bool>> EliminarCursoAsync(int usuarioId, int id, CancellationToken ct = default, int? adminId = null);
}
