namespace ProviEmplea.Services;

internal static class DetectorTipoArchivo
{
    private static readonly TipoArchivo Pdf = new("application/pdf", ".pdf");
    private static readonly TipoArchivo Png = new("image/png", ".png");
    private static readonly TipoArchivo Jpeg = new("image/jpeg", ".jpg");

    private static readonly byte[] FirmaPdf = "%PDF-"u8.ToArray();
    private static readonly byte[] FirmaPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] FirmaJpeg = [0xFF, 0xD8, 0xFF];

    public static TipoArchivo? Identificar(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(FirmaPdf)) return Pdf;
        if (bytes.StartsWith(FirmaPng)) return Png;
        if (bytes.StartsWith(FirmaJpeg)) return Jpeg;
        return null;
    }
}
