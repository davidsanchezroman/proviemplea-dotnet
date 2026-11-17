using Microsoft.Extensions.Options;

namespace ProviEmplea.Services;

/// <summary>Guarda comprobantes en disco (en Docker, un volumen persistente).</summary>
public class AlmacenamientoLocalComprobantes : IAlmacenamientoComprobantes
{
    private static readonly TipoArchivo Pdf = new("application/pdf", ".pdf");
    private static readonly TipoArchivo Png = new("image/png", ".png");
    private static readonly TipoArchivo Jpeg = new("image/jpeg", ".jpg");

    private static readonly byte[] FirmaPdf = "%PDF-"u8.ToArray();
    private static readonly byte[] FirmaPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] FirmaJpeg = [0xFF, 0xD8, 0xFF];

    private readonly string _directorio;

    public AlmacenamientoLocalComprobantes(IOptions<AlmacenamientoOptions> options, IWebHostEnvironment env)
    {
        var ruta = options.Value.RutaComprobantes;
        _directorio = Path.IsPathRooted(ruta) ? ruta : Path.Combine(env.ContentRootPath, ruta);
        Directory.CreateDirectory(_directorio);
    }

    public async Task<TipoArchivo?> DetectarTipoAsync(IFormFile archivo, CancellationToken ct = default)
    {
        var cabecera = new byte[8];
        await using var stream = archivo.OpenReadStream();
        var leidos = await stream.ReadAtLeastAsync(cabecera, cabecera.Length, throwOnEndOfStream: false, ct);
        return IdentificarPorFirma(cabecera.AsSpan(0, leidos));
    }

    private static TipoArchivo? IdentificarPorFirma(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(FirmaPdf)) return Pdf;
        if (bytes.StartsWith(FirmaPng)) return Png;
        if (bytes.StartsWith(FirmaJpeg)) return Jpeg;
        return null;
    }

    public async Task<string> GuardarAsync(IFormFile archivo, TipoArchivo tipo, CancellationToken ct = default)
    {
        // El nombre lo genera el servidor: nunca se usa el nombre enviado por el cliente.
        var nombre = $"{Guid.NewGuid():N}{tipo.Extension}";
        var ruta = Path.Combine(_directorio, nombre);

        await using var destino = new FileStream(ruta, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await archivo.CopyToAsync(destino, ct);
        return nombre;
    }

    public Stream? AbrirLectura(string nombreArchivo)
    {
        // GetFileName descarta cualquier ruta: solo se leen archivos del directorio de comprobantes.
        var ruta = Path.Combine(_directorio, Path.GetFileName(nombreArchivo));
        return File.Exists(ruta) ? new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
    }

    public void Eliminar(string nombreArchivo)
    {
        var ruta = Path.Combine(_directorio, Path.GetFileName(nombreArchivo));
        if (File.Exists(ruta)) File.Delete(ruta);
    }
}
