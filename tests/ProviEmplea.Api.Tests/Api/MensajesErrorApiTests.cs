using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Validation;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// Los 400 llegan con mensajes en español: el front muestra los textos de "errors" tal cual
/// (mensajeError), así que un texto por defecto de .NET aparecería en inglés en la pantalla.
/// </summary>
public sealed class MensajesErrorApiTests : IDisposable
{
    private readonly ApiFactory _app = new();
    private readonly HttpClient _anonimo;

    public MensajesErrorApiTests() => _anonimo = _app.CreateClient();

    public void Dispose() => _app.Dispose();

    private static async Task<string[]> Errores(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        return cuerpo.GetProperty("errors").EnumerateObject()
            .SelectMany(e => e.Value.EnumerateArray().Select(m => m.GetString()!))
            .ToArray();
    }

    private static void SinIngles(string[] errores) =>
        Assert.DoesNotContain(errores, e => e.StartsWith("The ") || e.StartsWith("A value") || e.Contains("JSON") || e.Contains("System."));

    [Theory]
    [InlineData("{\"comunaId\":\"\"}")]   // select sin elegir enviado como texto vacío
    [InlineData("{\"razonSocial\":\"Andes\"")] // JSON cortado
    public async Task Cuerpo_con_formato_invalido_responde_en_espanol(string json)
    {
        var errores = await Errores(await _anonimo.PostAsync("/api/empresas/registro",
            new StringContent(json, Encoding.UTF8, "application/json")));

        Assert.Contains(MensajesEnEspanol.FormatoInvalido, errores);
        SinIngles(errores);
    }

    [Fact]
    public async Task Largo_maximo_sin_mensaje_propio_antes_salia_en_ingles()
    {
        var errores = await Errores(await _anonimo.PostAsJsonAsync("/api/empresas/registro",
            new { telefono = new string('9', 25) }));

        Assert.Contains("El teléfono admite hasta 20 caracteres.", errores);
        SinIngles(errores);
    }

    [Fact]
    public async Task Formulario_con_numero_invalido_responde_en_espanol()
    {
        // El registro del vecino es multipart (lleva el comprobante): aquí actúan los mensajes del binding.
        var form = new MultipartFormDataContent { { new StringContent("abc"), "ComunaId" } };

        var errores = await Errores(await _anonimo.PostAsync("/api/vecinos/registro", form));

        Assert.Contains(MensajesEnEspanol.FormatoInvalido, errores);
        SinIngles(errores);
    }
}
