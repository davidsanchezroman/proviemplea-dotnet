using ProviEmplea.Data;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public sealed class AuditoriaDatosService : IAuditoriaDatosService
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _reloj;

    public AuditoriaDatosService(ApplicationDbContext db, TimeProvider reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    public async Task RegistrarAsync(
        int actorUsuarioId,
        string actorRol,
        string accion,
        string recurso,
        string? recursoId,
        string finalidad,
        CancellationToken ct = default)
    {
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = actorUsuarioId,
            ActorRol = actorRol,
            Accion = accion,
            Recurso = recurso,
            RecursoId = recursoId,
            Finalidad = finalidad,
            FechaUtc = _reloj.GetUtcNow().UtcDateTime,
        });
        await _db.SaveChangesAsync(ct);
    }
}
