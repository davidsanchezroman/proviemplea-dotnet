using System.Security.Cryptography;

namespace ProviEmplea.Auth;

/// <summary>Clave inicial que la OMIL entrega en persona (T-07): se muestra una vez y solo se guarda su hash.</summary>
public static class ClaveTemporal
{
    // Minúsculas y dígitos sin caracteres que se confunden al copiarlos a mano (0/o, 1/l/i).
    private const string Alfabeto = "abcdefghjkmnpqrstuvwxyz23456789";

    /// <example>k7mp-x3hd-q9wt</example>
    public static string Generar() =>
        string.Join('-', Enumerable.Range(0, 3).Select(_ => RandomNumberGenerator.GetString(Alfabeto, 4)));
}
