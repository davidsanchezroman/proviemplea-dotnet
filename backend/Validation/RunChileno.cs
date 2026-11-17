using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.Validation;

/// <summary>RUN chileno: normalización y validación del dígito verificador (módulo 11).</summary>
public static class RunChileno
{
    /// <summary>
    /// Devuelve el RUN como "12345678-5" (sin puntos, DV en mayúscula) o null si es inválido.
    /// Acepta "12.345.678-5", "12345678-5" y "123456785".
    /// </summary>
    public static string? Normalizar(string? run)
    {
        if (string.IsNullOrWhiteSpace(run)) return null;

        var limpio = run.Trim().Replace(".", "").Replace("-", "").ToUpperInvariant();
        if (limpio.Length is < 8 or > 9) return null;

        var cuerpo = limpio[..^1];
        var dv = limpio[^1];
        if (!cuerpo.All(char.IsAsciiDigit) || cuerpo[0] == '0') return null;

        return CalcularDv(cuerpo) == dv ? $"{cuerpo}-{dv}" : null;
    }

    private static char CalcularDv(string cuerpo)
    {
        int suma = 0, factor = 2;
        for (int i = cuerpo.Length - 1; i >= 0; i--)
        {
            suma += (cuerpo[i] - '0') * factor;
            factor = factor == 7 ? 2 : factor + 1;
        }

        return (11 - suma % 11) switch
        {
            11 => '0',
            10 => 'K',
            var r => (char)('0' + r)
        };
    }
}

/// <summary>Valida que el valor sea un RUN chileno con dígito verificador correcto.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class RunAttribute : ValidationAttribute
{
    public RunAttribute() : base("El RUN no es válido.") { }

    public override bool IsValid(object? value) =>
        value is null || (value is string s && RunChileno.Normalizar(s) is not null);
}
