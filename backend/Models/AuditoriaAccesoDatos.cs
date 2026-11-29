namespace ProviEmplea.Models;

public sealed class AuditoriaAccesoDatos
{
    public long Id { get; set; }
    public int ActorUsuarioId { get; set; }
    public string ActorRol { get; set; } = string.Empty;
    public string Accion { get; set; } = string.Empty;
    public string Recurso { get; set; } = string.Empty;
    public string? RecursoId { get; set; }
    public string Finalidad { get; set; } = string.Empty;
    public DateTime FechaUtc { get; set; }
}
