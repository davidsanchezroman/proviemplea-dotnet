using System.Net;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>Cabeceras de seguridad que exige producción (PB_20, plan de seguridad).</summary>
public sealed class CabecerasSeguridadApiTests : IDisposable
{
    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    // Entrada: petición HTTPS a un dominio real (fuera de Development). Acción: GET /api/health.
    // Resultado: Strict-Transport-Security con un año de vigencia (PB_20 A4).
    [Fact]
    public async Task Respuesta_HTTPS_exige_HTTPS_por_un_anio()
    {
        using var cliente = _app.CreateClient(new() { BaseAddress = new Uri("https://proviemplea.test") });

        var respuesta = await cliente.GetAsync("/api/health");

        Assert.True(respuesta.Headers.TryGetValues("Strict-Transport-Security", out var valores));
        Assert.Equal("max-age=31536000", Assert.Single(valores));
    }

    // Entrada: petición HTTP (desarrollo local sin TLS). Resultado: sin HSTS, que el navegador ignoraría.
    [Fact]
    public async Task Respuesta_HTTP_no_lleva_HSTS()
    {
        using var cliente = _app.CreateClient();

        var respuesta = await cliente.GetAsync("/api/health");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.False(respuesta.Headers.Contains("Strict-Transport-Security"));
    }

    // Configuración mínima para que el perfil Production arranque en la prueba (textos de prueba).
    private static Dictionary<string, string?> Produccion(string? hosts) => new()
    {
        ["environment"] = "Production",
        ["AllowedHosts"] = hosts,
        ["Cors:AllowedOrigins:0"] = "https://proviemplea.test",
        ["Almacenamiento:Proveedor"] = "AzureBlob",
        ["Almacenamiento:BlobServiceUri"] = "https://prueba.blob.core.windows.net",
        ["Almacenamiento:BlobContenedor"] = "comprobantes",
        ["Privacidad:EsProvisional"] = "false",
        ["Privacidad:Version"] = "PRUEBA-1",
        ["Privacidad:UrlPolitica"] = "https://politica.prueba.test/",
        ["Privacidad:TextoConsentimientoDatos"] = "Texto de prueba.",
        ["Privacidad:TextoConsentimientoInclusion"] = "Texto de prueba.",
        ["Privacidad:TextoConsentimientoContacto"] = "Texto de prueba.",
    };

    // Entrada: Production con AllowedHosts "*". Acción: iniciar la API. Resultado: no arranca (PB_20 A5).
    [Fact]
    public void Produccion_no_arranca_si_acepta_cualquier_dominio()
    {
        using var app = new ApiFactory(Produccion("*"));

        var error = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("AllowedHosts", error.ToString());
    }

    // Entrada: Production con el dominio publicado. Acción: GET con Host propio y con Host ajeno.
    // Resultado: 200 y 400.
    [Fact]
    public async Task Produccion_rechaza_un_Host_ajeno()
    {
        using var app = new ApiFactory(Produccion("proviemplea.test"));
        using var cliente = app.CreateClient(new() { BaseAddress = new Uri("https://proviemplea.test") });

        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/health")).StatusCode);
        using var ajena = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        ajena.Headers.Host = "atacante.test";
        Assert.Equal(HttpStatusCode.BadRequest, (await cliente.SendAsync(ajena)).StatusCode);
    }
}
