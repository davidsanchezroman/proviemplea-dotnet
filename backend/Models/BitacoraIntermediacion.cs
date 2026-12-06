namespace ProviEmplea.Models;

public sealed class BitacoraIntermediacion
{
    public long Id { get; set; }
    public int IdSolicitud { get; set; }
    public int ActorUsuarioId { get; set; }
    public string ActorRol { get; set; } = string.Empty;
    public string TipoAccion { get; set; } = string.Empty;
    public string? EstadoAnterior { get; set; }
    public string? EstadoNuevo { get; set; }
    public string Observacion { get; set; } = string.Empty;
    public string? ObservacionTalento { get; set; }
    public DateTimeOffset FechaRegistro { get; set; }

    public SolicitudTalento Solicitud { get; set; } = null!;
    public Usuario Actor { get; set; } = null!;
}

public static class TiposAccionIntermediacion
{
    public const string Creacion = "Creacion";
    public const string CambioEstado = "CambioEstado";
    public const string Llamada = "Llamada";
    public const string Correo = "Correo";
    public const string WhatsApp = "WhatsApp";
    public const string Derivacion = "Derivacion";
    public const string Cierre = "Cierre";
    public const string Otro = "Otro";

    public static readonly string[] Notas =
        [Llamada, Correo, WhatsApp, Otro];
}
