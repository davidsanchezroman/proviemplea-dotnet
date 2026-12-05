namespace ProviEmplea.Models;

public sealed class AuditoriaAccesoPii
{
    public long Id { get; set; }
    public int IdUsuarioOmil { get; set; }
    public int IdTalento { get; set; }
    public int IdSolicitud { get; set; }
    public DateTimeOffset FechaAcceso { get; set; }
}
