namespace ProviEmplea.Services;

public interface IAuditoriaDatosService
{
    Task RegistrarAsync(
        int actorUsuarioId,
        string actorRol,
        string accion,
        string recurso,
        string? recursoId,
        string finalidad,
        CancellationToken ct = default);
}
