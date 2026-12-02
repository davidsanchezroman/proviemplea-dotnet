namespace ProviEmplea.Models;

public class SolicitudTalento
{
    public int Id { get; set; }
    public int EmpresaId { get; set; }
    public int PerfilLaboralId { get; set; }
    public DateTimeOffset FechaSolicitudUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FechaAutorizacionUtc { get; set; }
    public string Estado { get; set; } = EstadosSolicitudTalento.PendienteOmil;
    public bool ProcesoActivo { get; set; } = true;

    public Empresa Empresa { get; set; } = null!;
    public PerfilLaboral PerfilLaboral { get; set; } = null!;
}

public static class EstadosSolicitudTalento
{
    public const string PendienteOmil = "Pendiente OMIL";
    public const string Autorizada = "Autorizada";
}
