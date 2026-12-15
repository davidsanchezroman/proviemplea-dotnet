using ProviEmplea.Auth;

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

    /// <summary>
    /// Registra una operación sobre el CV del vecino. Si la hace un ejecutivo OMIL (<paramref name="adminId"/>),
    /// él es el autor y el recurso incluye al vecino ("vecinoId/recursoId"), para no perder de quién era
    /// un antecedente eliminado.
    /// </summary>
    Task RegistrarCvAsync(
        int vecinoId,
        int? adminId,
        string accion,
        string recurso,
        string recursoId,
        CancellationToken ct = default) =>
        adminId is { } admin
            ? RegistrarAsync(admin, Roles.AdminOmil, accion == "ConsultaPropia" ? "Consulta" : accion,
                recurso, $"{vecinoId}/{recursoId}", "AtencionPresencialOMIL", ct)
            : RegistrarAsync(vecinoId, Roles.Vecino, accion, recurso, recursoId, "GestionCV", ct);
}
