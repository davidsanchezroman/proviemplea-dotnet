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
    public ICollection<HistorialEtapaSolicitud> Historial { get; set; } = new List<HistorialEtapaSolicitud>();
}

/// <summary>Etapas del proceso de selección (V16). Los finales cierran el proceso.</summary>
public static class EstadosSolicitudTalento
{
    public const string PendienteOmil = "Pendiente OMIL";
    public const string Autorizada = "Autorizada";
    public const string Entrevista = "Entrevista";
    public const string Contratado = "Contratado";
    public const string NoSeleccionado = "No seleccionado";
    public const string Cerrada = "Cerrada";

    public static readonly IReadOnlyList<string> Activos = [PendienteOmil, Autorizada, Entrevista];
    public static readonly IReadOnlyList<string> Finales = [Contratado, NoSeleccionado, Cerrada];
    public static readonly IReadOnlyList<string> Todos = [.. Activos, .. Finales];
}

/// <summary>
/// Matriz de transiciones que puede registrar la OMIL. "Autorizada" no figura como
/// destino: se fija solo al autorizar la liberación de contacto (con sus controles).
/// </summary>
public static class TransicionesSolicitudTalento
{
    private static readonly Dictionary<string, string[]> Permitidas = new()
    {
        [EstadosSolicitudTalento.PendienteOmil] = [EstadosSolicitudTalento.Cerrada],
        [EstadosSolicitudTalento.Autorizada] =
        [
            EstadosSolicitudTalento.Entrevista, EstadosSolicitudTalento.Contratado,
            EstadosSolicitudTalento.NoSeleccionado, EstadosSolicitudTalento.Cerrada,
        ],
        [EstadosSolicitudTalento.Entrevista] =
        [
            EstadosSolicitudTalento.Contratado, EstadosSolicitudTalento.NoSeleccionado,
            EstadosSolicitudTalento.Cerrada,
        ],
    };

    public static bool EsValida(string desde, string hacia) =>
        Permitidas.TryGetValue(desde, out var destinos) && destinos.Contains(hacia);

    public static bool EsFinal(string estado) => EstadosSolicitudTalento.Finales.Contains(estado);

    public static bool RequiereMotivo(string estado) =>
        estado is EstadosSolicitudTalento.Cerrada or EstadosSolicitudTalento.NoSeleccionado;
}
