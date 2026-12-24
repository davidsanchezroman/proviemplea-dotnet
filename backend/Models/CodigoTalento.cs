using System.Globalization;

namespace ProviEmplea.Models;

/// <summary>Identificador anónimo del perfil en la vitrina. Mismo formato que vw_cv_ciego.</summary>
public static class CodigoTalento
{
    public static string Formatear(int perfilId) => $"TAL-{perfilId:D6}";

    public static bool TryParse(string? codigo, out int perfilId)
    {
        perfilId = 0;
        if (codigo is null
            || !codigo.StartsWith("TAL-", StringComparison.Ordinal)
            || !int.TryParse(codigo.AsSpan(4), NumberStyles.None, CultureInfo.InvariantCulture, out perfilId)
            || perfilId <= 0
            || !string.Equals(Formatear(perfilId), codigo, StringComparison.Ordinal))
        {
            perfilId = 0;
            return false;
        }

        return true;
    }
}
