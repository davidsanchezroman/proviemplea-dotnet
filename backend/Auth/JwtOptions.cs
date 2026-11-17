using System.Text;

namespace ProviEmplea.Auth;

public class JwtOptions
{
    public const string Seccion = "Jwt";

    /// <summary>Largo mínimo de la clave HMAC-SHA256 (256 bits).</summary>
    public const int BytesMinimosClave = 32;

    public string Issuer { get; set; } = "ProviEmplea";
    public string Audience { get; set; } = "ProviEmplea.Frontend";

    /// <summary>Clave de firma. Solo por variable de entorno (Jwt__Key); nunca en archivos versionados.</summary>
    public string Key { get; set; } = string.Empty;

    public int MinutosExpiracion { get; set; } = 60;

    /// <summary>Falla al iniciar si la clave falta o es corta, en vez de emitir tokens débiles.</summary>
    public byte[] ObtenerClaveValidada()
    {
        var bytes = Encoding.UTF8.GetBytes(Key ?? string.Empty);
        if (bytes.Length < BytesMinimosClave)
            throw new InvalidOperationException(
                $"Falta la clave JWT o tiene menos de {BytesMinimosClave} bytes. Defina Jwt__Key (JWT_KEY en .env).");
        return bytes;
    }
}
