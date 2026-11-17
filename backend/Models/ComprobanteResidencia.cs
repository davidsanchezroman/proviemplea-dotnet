namespace ProviEmplea.Models;

public class ComprobanteResidencia
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string NombreArchivoOriginal { get; set; } = string.Empty;

    /// <summary>Nombre del archivo dentro del directorio de comprobantes (no es una ruta absoluta).</summary>
    public string RutaAlmacenamiento { get; set; } = string.Empty;
    public string TipoContenido { get; set; } = string.Empty;
    public int TamanoBytes { get; set; }
    public DateTime FechaCarga { get; set; } = DateTime.UtcNow;

    // Relaciones
    public Usuario Usuario { get; set; } = null!;
}
