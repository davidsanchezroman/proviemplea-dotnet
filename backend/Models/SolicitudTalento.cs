namespace ProviEmplea.Models;

public class SolicitudTalento
{
    public int Id { get; set; }
    public int EmpresaId { get; set; }
    public int PerfilLaboralId { get; set; }
    public DateTimeOffset FechaSolicitudUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? FechaAutorizacionUtc { get; set; }
    public int? IdEjecutivoOmilAsignado { get; set; }
    public string? CargoReferencia { get; set; }
    public string? MensajeEmpresa { get; set; }
    public string? MotivoCierre { get; set; }
    public DateTimeOffset FechaUltimaActualizacionUtc { get; set; } = DateTimeOffset.UtcNow;
    public string Estado { get; set; } = EstadosSolicitudTalento.NuevaSolicitud;
    public bool ProcesoActivo { get; set; } = true;

    public Empresa Empresa { get; set; } = null!;
    public PerfilLaboral PerfilLaboral { get; set; } = null!;
    public Usuario? EjecutivoOmilAsignado { get; set; }
    public ICollection<BitacoraIntermediacion> Bitacora { get; set; } = new List<BitacoraIntermediacion>();
}

public static class EstadosSolicitudTalento
{
    public const string PendienteOmil = "Pendiente OMIL";
    public const string Autorizada = "Autorizada";
    public const string NuevaSolicitud = "NuevaSolicitud";
    public const string EnGestion = "EnGestion";
    public const string DerivadoEmpresa = "DerivadoEmpresa";
    public const string Colocado = "Colocado";
    public const string CerradoSinColocacion = "CerradoSinColocacion";

    public static readonly string[] Todos =
    [
        NuevaSolicitud,
        EnGestion,
        DerivadoEmpresa,
        Colocado,
        CerradoSinColocacion,
    ];

    public static readonly IReadOnlyList<string> Activos = [NuevaSolicitud, EnGestion, DerivadoEmpresa];
}
