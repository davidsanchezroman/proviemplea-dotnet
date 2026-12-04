using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IAntecedentesService
{
    Task<Resultado<IReadOnlyList<AntecedenteEducacionalRespuestaDto>>> ListarEstudiosAsync(int usuarioId, CancellationToken ct = default);
    Task<Resultado<AntecedenteEducacionalRespuestaDto>> CrearEstudioAsync(int usuarioId, AntecedenteEducacionalDto dto, CancellationToken ct = default);
    Task<Resultado<AntecedenteEducacionalRespuestaDto>> ActualizarEstudioAsync(int usuarioId, int id, AntecedenteEducacionalDto dto, CancellationToken ct = default);
    Task<Resultado<bool>> EliminarEstudioAsync(int usuarioId, int id, CancellationToken ct = default);
    Task<Resultado<IReadOnlyList<ExperienciaLaboralRespuestaDto>>> ListarExperienciasAsync(int usuarioId, CancellationToken ct = default);
    Task<Resultado<ExperienciaLaboralRespuestaDto>> CrearExperienciaAsync(int usuarioId, ExperienciaLaboralDto dto, CancellationToken ct = default);
    Task<Resultado<ExperienciaLaboralRespuestaDto>> ActualizarExperienciaAsync(int usuarioId, int id, ExperienciaLaboralDto dto, CancellationToken ct = default);
    Task<Resultado<bool>> EliminarExperienciaAsync(int usuarioId, int id, CancellationToken ct = default);
    Task<Resultado<IReadOnlyList<CursoComplementarioRespuestaDto>>> ListarCursosAsync(int usuarioId, CancellationToken ct = default);
    Task<Resultado<CursoComplementarioRespuestaDto>> CrearCursoAsync(int usuarioId, CursoComplementarioDto dto, CancellationToken ct = default);
    Task<Resultado<CursoComplementarioRespuestaDto>> ActualizarCursoAsync(int usuarioId, int id, CursoComplementarioDto dto, CancellationToken ct = default);
    Task<Resultado<bool>> EliminarCursoAsync(int usuarioId, int id, CancellationToken ct = default);
}
