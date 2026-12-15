using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Microsoft.Extensions.Options;

namespace ProviEmplea.Services;

public sealed class AlmacenamientoAzureBlobComprobantes : IAlmacenamientoComprobantes
{
    private readonly BlobContainerClient _contenedor;

    public AlmacenamientoAzureBlobComprobantes(
        BlobServiceClient cliente,
        IOptions<AlmacenamientoOptions> opciones)
    {
        _contenedor = cliente.GetBlobContainerClient(opciones.Value.BlobContenedor!);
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
        var nombre = $"{Guid.NewGuid():N}{tipo.Extension}";
        var blob = _contenedor.GetBlobClient(nombre);

        await using var contenido = archivo.OpenReadStream();
        await blob.UploadAsync(contenido, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = tipo.ContentType },
        }, ct);

        return nombre;
    }

    public async Task<Stream?> AbrirLecturaAsync(string nombreArchivo, CancellationToken ct = default)
    {
        var blob = _contenedor.GetBlobClient(NombreSeguro(nombreArchivo));
        try
        {
            var descarga = await blob.DownloadStreamingAsync(cancellationToken: ct);
            return descarga.Value.Content;
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task EliminarAsync(string nombreArchivo, CancellationToken ct = default)
    {
        var blob = _contenedor.GetBlobClient(NombreSeguro(nombreArchivo));
        await blob.DeleteIfExistsAsync(cancellationToken: ct);
    }

    private static string NombreSeguro(string nombreArchivo) =>
        Path.GetFileName(nombreArchivo.Replace('\\', '/'));
}
