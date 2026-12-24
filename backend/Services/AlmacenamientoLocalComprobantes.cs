using Microsoft.Extensions.Options;

namespace ProviEmplea.Services;

/// <summary>Guarda comprobantes en disco (en Docker, un volumen persistente).</summary>
public class AlmacenamientoLocalComprobantes : IAlmacenamientoComprobantes
{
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
        return DetectorTipoArchivo.Identificar(cabecera.AsSpan(0, leidos));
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

    public Task<Stream?> AbrirLecturaAsync(string nombreArchivo, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        // GetFileName descarta cualquier ruta: solo se leen archivos del directorio de comprobantes.
        var ruta = Path.Combine(_directorio, Path.GetFileName(nombreArchivo));
        Stream? stream = File.Exists(ruta) ? new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
        return Task.FromResult(stream);
    }

    public Task EliminarAsync(string nombreArchivo, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        var ruta = Path.Combine(_directorio, Path.GetFileName(nombreArchivo));
        if (File.Exists(ruta)) File.Delete(ruta);
        return Task.CompletedTask;
    }
}
