namespace ProviEmplea.Models;

/// <summary>
/// Cambio de etapa de una solicitud de talento (V16). EstadoAnterior nulo indica la
/// creación; ActorUsuarioId nulo, una fila reconstruida por la migración.
/// </summary>
public class HistorialEtapaSolicitud
{
    public int Id { get; set; }
    public int SolicitudTalentoId { get; set; }
    public string? EstadoAnterior { get; set; }
    public string EstadoNuevo { get; set; } = string.Empty;
    public int? ActorUsuarioId { get; set; }
    public string? Motivo { get; set; }
    public DateTimeOffset FechaUtc { get; set; }

    public SolicitudTalento SolicitudTalento { get; set; } = null!;
}
