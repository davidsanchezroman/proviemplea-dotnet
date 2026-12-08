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
}
