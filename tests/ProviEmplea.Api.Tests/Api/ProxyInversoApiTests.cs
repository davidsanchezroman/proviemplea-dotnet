using System.Net;
using System.Net.Http.Json;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// Límite de login detrás de un proxy inverso (ingress de Azure, nginx de un solo origen; PB_20 A3).
/// Con ASPNETCORE_FORWARDEDHEADERS_ENABLED=true la API toma la IP real de X-Forwarded-For; sin
/// esa variable ignora la cabecera, para que nadie la falsifique cuando no hay proxy delante.
/// </summary>
public sealed class ProxyInversoApiTests
{
    private const string Ruta = "/api/auth/login";

    private static async Task<HttpStatusCode> LoginFallidoDesde(HttpClient cliente, string ip)
    {
        using var peticion = new HttpRequestMessage(HttpMethod.Post, Ruta)
        {
            Content = JsonContent.Create(new { email = "nadie@proxy.invalid", password = "Clave2026!" }),
        };
        peticion.Headers.Add("X-Forwarded-For", ip);
        return (await cliente.SendAsync(peticion)).StatusCode;
    }

    // Entrada: proxy habilitado y 10 logins fallidos desde una IP. Acción: login desde otra IP.
    // Resultado: la primera IP queda limitada (429) y la segunda no (401).
    [Fact]
    public async Task Con_proxy_cada_cliente_tiene_su_propio_limite_de_login()
    {
        using var app = new ApiFactory(new Dictionary<string, string?> { ["FORWARDEDHEADERS_ENABLED"] = "true" });
        using var cliente = app.CreateClient();
        for (var i = 0; i < 10; i++) await LoginFallidoDesde(cliente, "203.0.113.10");

        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginFallidoDesde(cliente, "203.0.113.10"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginFallidoDesde(cliente, "203.0.113.20"));
    }

    // Entrada: sin proxy configurado. Acción: cambiar X-Forwarded-For en cada intento.
    // Resultado: la cabecera no evita el límite (no se confía en ella).
    [Fact]
    public async Task Sin_proxy_X_Forwarded_For_no_evade_el_limite()
    {
        using var app = new ApiFactory();
        using var cliente = app.CreateClient();
        for (var i = 0; i < 10; i++) await LoginFallidoDesde(cliente, $"203.0.113.{i}");

        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginFallidoDesde(cliente, "203.0.113.99"));
    }
}
