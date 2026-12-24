using System.Text;
using Microsoft.AspNetCore.Http;

namespace ProviEmplea.Api.Tests.Soporte;

/// <summary>Archivos de prueba con firmas reales (magic bytes).</summary>
public static class Archivos
{
    public static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj<<>>endobj\ntrailer<<>>\n%%EOF\n");
    public static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
    public static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46];

    /// <summary>Ejecutable de Windows (firma "MZ") renombrado como PDF.</summary>
    public static readonly byte[] ExeDisfrazado = [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00];

    public static byte[] PdfDeTamano(int bytes)
    {
        var contenido = new byte[bytes];
        var firma = Encoding.ASCII.GetBytes("%PDF-");
        firma.AsSpan(0, Math.Min(firma.Length, bytes)).CopyTo(contenido);
        return contenido;
    }

    public static IFormFile ComoFormFile(byte[] contenido, string nombre, string contentType = "application/pdf") =>
        new FormFile(new MemoryStream(contenido), 0, contenido.Length, "Comprobante", nombre)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType,
        };
}
