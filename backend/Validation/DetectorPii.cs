using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ProviEmplea.Validation;

/// <summary>
/// Detecta datos personales en textos libres del CV ciego (competencias, idiomas) que la
/// vitrina mostrará a las empresas. Es una barrera adicional: la vista ya excluye las columnas PII.
/// </summary>
public static partial class DetectorPii
{
    [GeneratedRegex(@"[^\s@]+@[^\s@]+\.[^\s@]+")]
    private static partial Regex Email();

    [GeneratedRegex(@"(https?://|www\.)", RegexOptions.IgnoreCase)]
    private static partial Regex Url();

    // RUN escrito con puntos o guion (12.345.678-5, 12345678-K). Sin separadores se
    // confunde con un teléfono de 9 dígitos; ese caso lo cubre la regla de teléfono.
    [GeneratedRegex(@"\b\d{1,2}\.\d{3}\.\d{3}-?[\dkK]\b|\b\d{7,8}-[\dkK]\b")]
    private static partial Regex Run();

    /// <summary>Partículas frecuentes en nombres que también aparecen en textos profesionales.</summary>
    private static readonly HashSet<string> ParticulasNombre = ["del", "las", "los", "san", "santa", "van", "von"];

    // Secuencias de dígitos con separadores típicos de teléfono (+56 9 1234 5678).
    [GeneratedRegex(@"\+?\d[\d\s\-().]*\d")]
    private static partial Regex SecuenciaNumerica();

    /// <summary>Teléfonos chilenos tienen 9 dígitos; menos que eso son años, versiones o cantidades.</summary>
    private const int DigitosMinimosTelefono = 9;

    /// <summary>Devuelve el motivo si el texto contiene PII, o null si está limpio.</summary>
    public static string? Detectar(string texto, string? nombreCompleto = null)
    {
        if (Email().IsMatch(texto)) return "contiene un correo electrónico";
        if (Url().IsMatch(texto)) return "contiene un enlace";
        if (Run().IsMatch(texto)) return "contiene un RUN";
        if (SecuenciaNumerica().Matches(texto).Any(m => m.Value.Count(char.IsAsciiDigit) >= DigitosMinimosTelefono))
            return "contiene un número de teléfono";
        if (nombreCompleto is not null && ContieneNombre(texto, nombreCompleto)) return "contiene tu nombre";
        return null;
    }

    private static bool ContieneNombre(string texto, string nombreCompleto)
    {
        var palabrasTexto = Palabras(texto).ToHashSet();
        return Palabras(nombreCompleto)
            .Where(p => p.Length >= 3 && !ParticulasNombre.Contains(p))
            .Any(palabrasTexto.Contains);
    }

    /// <summary>Palabras en minúsculas y sin tildes, para comparar "José" con "jose".</summary>
    private static IEnumerable<string> Palabras(string texto)
    {
        var sinTildes = new StringBuilder();
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sinTildes.Append(char.ToLowerInvariant(c));

        return sinTildes.ToString()
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Trim('.', ',', ';', ':', '(', ')', '-', '/', '"', '\''))
            .Where(p => p.Length > 0);
    }
}
