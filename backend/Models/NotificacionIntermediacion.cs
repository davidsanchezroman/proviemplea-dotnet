namespace ProviEmplea.Models;

public sealed class NotificacionIntermediacion
{
    public long Id { get; set; }
    public int IdSolicitud { get; set; }
    public int UsuarioId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public string Titulo { get; set; } = string.Empty;
    public string Mensaje { get; set; } = string.Empty;
    public DateTimeOffset FechaUtc { get; set; }
    public bool Leida { get; set; }
    public DateTimeOffset? FechaLecturaUtc { get; set; }

    public SolicitudTalento Solicitud { get; set; } = null!;
    public Usuario Usuario { get; set; } = null!;
}

public static class TiposNotificacionIntermediacion
{
    public const string NuevaSolicitud = "NuevaSolicitud";
    public const string CambioEstado = "CambioEstado";
    public const string ActualizacionOmil = "ActualizacionOMIL";
}
