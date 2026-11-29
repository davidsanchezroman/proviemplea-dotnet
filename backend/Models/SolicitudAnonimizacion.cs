namespace ProviEmplea.Models;

public sealed class SolicitudAnonimizacion
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public Usuario Usuario { get; set; } = null!;
    public string Estado { get; set; } = EstadosSolicitudAnonimizacion.Pendiente;
    public DateTime FechaSolicitudUtc { get; set; }
    public DateTime? FechaResolucionUtc { get; set; }
    public int? AdminId { get; set; }
    public string? MotivoResolucion { get; set; }
}

public static class EstadosSolicitudAnonimizacion
{
    public const string Pendiente = "Pendiente";
    public const string Completada = "Completada";
    public const string Rechazada = "Rechazada";
}
