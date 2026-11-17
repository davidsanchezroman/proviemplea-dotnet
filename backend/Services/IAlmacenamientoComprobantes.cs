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
    void Eliminar(string nombreArchivo);

    /// <summary>Abre un archivo guardado para lectura, o null si no existe.</summary>
    Stream? AbrirLectura(string nombreArchivo);
}

public record TipoArchivo(string ContentType, string Extension);

public class AlmacenamientoOptions
{
    public const string Seccion = "Almacenamiento";

    /// <summary>Directorio de comprobantes. Si es relativo, se resuelve desde el ContentRoot.</summary>
    public string RutaComprobantes { get; set; } = "uploads/comprobantes";

    public long TamanoMaximoBytes { get; set; } = 5 * 1024 * 1024;
}
