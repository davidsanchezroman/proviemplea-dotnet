namespace ProviEmplea.Services;

public interface IAlmacenamientoComprobantes
{
    /// <summary>
    /// Identifica el tipo real del archivo por su firma (magic bytes).
    /// Devuelve null si no es PDF, PNG ni JPEG.
    /// </summary>
    Task<TipoArchivo?> DetectarTipoAsync(IFormFile archivo, CancellationToken ct = default);

    /// <summary>Guarda el archivo con un nombre aleatorio y devuelve ese nombre.</summary>
    Task<string> GuardarAsync(IFormFile archivo, TipoArchivo tipo, CancellationToken ct = default);

    /// <summary>Elimina un archivo guardado. No falla si ya no existe.</summary>
    Task EliminarAsync(string nombreArchivo, CancellationToken ct = default);

    /// <summary>Abre un archivo guardado para lectura, o null si no existe.</summary>
    Task<Stream?> AbrirLecturaAsync(string nombreArchivo, CancellationToken ct = default);
}

public record TipoArchivo(string ContentType, string Extension);

public class AlmacenamientoOptions
{
    public const string Seccion = "Almacenamiento";

    public string Proveedor { get; set; } = "Local";

    /// <summary>Directorio de comprobantes. Si es relativo, se resuelve desde el ContentRoot.</summary>
    public string RutaComprobantes { get; set; } = "uploads/comprobantes";

    public string? BlobServiceUri { get; set; }

    public string? BlobContenedor { get; set; }

    public long TamanoMaximoBytes { get; set; } = 5 * 1024 * 1024;
}
