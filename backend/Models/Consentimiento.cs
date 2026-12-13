namespace ProviEmplea.Models;

public sealed class Consentimiento
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public bool Aceptado { get; set; }
    public string VersionDocumento { get; set; } = string.Empty;
    public string UrlDocumento { get; set; } = string.Empty;
    public string TextoConsentimiento { get; set; } = string.Empty;
    public DateTime FechaUtc { get; set; }
    public string Origen { get; set; } = string.Empty;
    /// <summary>Dónde quedó el documento firmado en un alta presencial; nulo si se aceptó en línea.</summary>
    public string? Respaldo { get; set; }

    public Usuario Usuario { get; set; } = null!;
}

public static class TiposConsentimiento
{
    public const string DatosPersonales = "DatosPersonales";
    public const string InclusionLaboral = "InclusionLaboral";
}
