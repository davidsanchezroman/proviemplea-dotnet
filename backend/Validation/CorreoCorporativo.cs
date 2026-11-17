using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.Validation;

/// <summary>
/// RF_03: las empresas se registran con correo corporativo. Se rechazan los proveedores de
/// correo gratuito, que no acreditan pertenencia a la organización.
/// </summary>
public static class CorreoCorporativo
{
    private static readonly HashSet<string> DominiosGratuitos = new(StringComparer.OrdinalIgnoreCase)
    {
        "gmail.com", "googlemail.com",
        "hotmail.com", "hotmail.es", "hotmail.cl", "outlook.com", "outlook.es", "outlook.cl",
        "live.com", "live.cl", "msn.com",
        "yahoo.com", "yahoo.es", "yahoo.cl", "ymail.com",
        "icloud.com", "me.com", "mac.com",
        "aol.com", "protonmail.com", "proton.me", "gmx.com", "gmx.net",
        "mail.com", "yandex.com", "zoho.com", "tutanota.com", "fastmail.com",
    };

    /// <summary>Dominio en minúsculas ("andes.cl") o null si el correo no tiene formato válido.</summary>
    public static string? Dominio(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return null;
        var partes = email.Trim().Split('@');
        return partes.Length == 2 && partes[0].Length > 0 && partes[1].Contains('.')
            ? partes[1].ToLowerInvariant()
            : null;
    }

    public static bool EsCorporativo(string? email) =>
        Dominio(email) is { } dominio
        && !DominiosGratuitos.Contains(dominio)
        && !DominiosGratuitos.Any(g => dominio.EndsWith("." + g, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Valida que el correo no sea de un proveedor gratuito (gmail, hotmail, etc.).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class CorreoCorporativoAttribute : ValidationAttribute
{
    public CorreoCorporativoAttribute()
        : base("Debe usar un correo corporativo de la empresa (no gmail, hotmail, outlook u otros gratuitos).") { }

    public override bool IsValid(object? value) =>
        value is null || (value is string s && CorreoCorporativo.EsCorporativo(s));
}

/// <summary>Valida el RUT de una organización (mismo dígito verificador que el RUN).</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class RutEmpresaAttribute : ValidationAttribute
{
    public RutEmpresaAttribute() : base("El RUT de la empresa no es válido.") { }

    public override bool IsValid(object? value) =>
        value is null || (value is string s && RunChileno.Normalizar(s) is not null);
}
