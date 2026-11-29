using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>Contrato HTTP de POST /api/vecinos/registro: códigos y errores que verá el frontend.</summary>
public sealed class RegistroVecinosApiTests : IDisposable
{
    private const string Ruta = "/api/vecinos/registro";

    private readonly ApiFactory _app = new();
    private readonly HttpClient _cliente;
    private readonly int _providenciaId;

    public RegistroVecinosApiTests()
    {
        _cliente = _app.CreateClient();
        _providenciaId = _app.SembrarComunas();
    }

    public void Dispose() => _app.Dispose();

    private MultipartFormDataContent Formulario(
        string run = "12.345.678-5", string email = "vecina@test.cl", string password = "Clave2026!",
        int? comunaId = null, byte[]? archivo = null, bool incluirArchivo = true, bool acepta = true)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(run), "Run" },
            { new StringContent("Vecina Prueba"), "NombreCompleto" },
            { new StringContent(email), "Email" },
            { new StringContent(password), "Password" },
            { new StringContent((comunaId ?? _providenciaId).ToString()), "ComunaId" },
            { new StringContent(acepta ? "true" : "false"), "AceptaTratamientoDatos" },
        };
        if (incluirArchivo)
        {
            var contenido = new ByteArrayContent(archivo ?? Archivos.Pdf);
            contenido.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            form.Add(contenido, "Comprobante", "boleta.pdf");
        }
        return form;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) =>
        await r.Content.ReadFromJsonAsync<JsonElement>();

    private static string[] ErroresDe(JsonElement problema, string campo) =>
        problema.GetProperty("errors").GetProperty(campo).EnumerateArray().Select(e => e.GetString()!).ToArray();

    [Fact]
    public async Task Registro_valido_responde_201_con_estado_pendiente_y_sin_contrasena()
    {
        var respuesta = await _cliente.PostAsync(Ruta, Formulario());

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.Equal("Pendiente", cuerpo.GetProperty("estadoValidacion").GetString());
        Assert.Equal("vecina@test.cl", cuerpo.GetProperty("email").GetString());
        Assert.True(cuerpo.GetProperty("id").GetInt32() > 0);

        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("password", texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("12345678", texto); // tampoco devuelve el RUN
        Assert.Single(Directory.GetFiles(_app.DirectorioComprobantes));
        _app.EnBd(db =>
        {
            var usuario = db.Usuarios.Single(u => u.Email == "vecina@test.cl");
            var consentimiento = Assert.Single(db.Consentimientos.Where(c =>
                c.UsuarioId == usuario.Id && c.Tipo == TiposConsentimiento.DatosPersonales));
            Assert.True(consentimiento.Aceptado);
            Assert.Contains("MUESTRA", consentimiento.VersionDocumento);
            Assert.Contains("NO APROBADA", consentimiento.TextoConsentimiento);
        });
    }

    [Fact]
    public async Task Registro_repetido_responde_409()
    {
        await _cliente.PostAsync(Ruta, Formulario());

        var respuesta = await _cliente.PostAsync(Ruta, Formulario(email: "otra@test.cl"));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
    }

    [Fact]
    public async Task Sin_aceptar_tratamiento_no_crea_cuenta_ni_guarda_comprobante()
    {
        using var form = Formulario(acepta: false);

        var respuesta = await _cliente.PostAsync(Ruta, form);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("AceptaTratamientoDatos", await respuesta.Content.ReadAsStringAsync());
        Assert.Empty(Directory.GetFiles(_app.DirectorioComprobantes));
        _app.EnBd(db => Assert.Empty(db.Usuarios));
    }

    [Fact]
    public async Task Run_invalido_responde_400_en_el_campo_Run()
    {
        var respuesta = await _cliente.PostAsync(Ruta, Formulario(run: "12.345.678-K"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("El RUN no es válido.", ErroresDe(await Json(respuesta), "Run"));
    }

    [Fact]
    public async Task Archivo_disfrazado_responde_400_en_el_campo_Comprobante()
    {
        var respuesta = await _cliente.PostAsync(Ruta, Formulario(archivo: Archivos.ExeDisfrazado));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.NotEmpty(ErroresDe(await Json(respuesta), "Comprobante"));
    }

    [Fact]
    public async Task Sin_archivo_y_con_clave_corta_responde_400_con_ambos_errores()
    {
        var respuesta = await _cliente.PostAsync(Ruta, Formulario(password: "123", incluirArchivo: false));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var problema = await Json(respuesta);
        Assert.NotEmpty(ErroresDe(problema, "Password"));
        Assert.NotEmpty(ErroresDe(problema, "Comprobante"));
    }

    [Fact]
    public async Task Comuna_inexistente_responde_400_en_el_campo_ComunaId()
    {
        var respuesta = await _cliente.PostAsync(Ruta, Formulario(comunaId: 99999));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("La comuna indicada no existe.", ErroresDe(await Json(respuesta), "ComunaId"));
    }
}
