using System.Net;
using System.Net.Http.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.DTOs;

namespace ProviEmplea.Api.Tests.Api;

public sealed class ComunasApiTests : IDisposable
{
    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Lista_comunas_con_Providencia_primero_y_el_resto_por_nombre()
    {
        _app.SembrarComunas();

        var respuesta = await _app.CreateClient().GetAsync("/api/comunas");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var comunas = await respuesta.Content.ReadFromJsonAsync<List<ComunaDto>>();
        Assert.NotNull(comunas);
        Assert.Equal(["Providencia", "Las Condes", "Ñuñoa"], comunas.Select(c => c.Nombre));
        Assert.True(comunas[0].EsProvidencia);
        Assert.All(comunas, c => Assert.Equal("Metropolitana de Santiago", c.Region));
    }
}
