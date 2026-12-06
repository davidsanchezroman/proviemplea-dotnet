using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// POST /api/vecinos/comprobante: un vecino rechazado (que no puede iniciar sesión) sube un
/// comprobante nuevo con su correo y contraseña, y su cuenta vuelve a Pendiente.
/// </summary>
public sealed class NuevoComprobanteApiTests : IDisposable
{
    private const string Ruta = "/api/vecinos/comprobante";
    private const string Email = "rechazada@comprobante.invalid";
    private const string Clave = "Clave2026!";

    private readonly ApiFactory _app = new();
    private readonly HttpClient _cliente;
    private readonly int _usuarioId;

    public NuevoComprobanteApiTests()
    {
        _app.SembrarComunas();
        _cliente = _app.CreateClient();
        _usuarioId = _app.CrearUsuario(Email, Clave, estado: EstadosValidacion.Rechazada);
    }

    public void Dispose() => _app.Dispose();

    private static MultipartFormDataContent Formulario(string email = Email, string clave = Clave, byte[]? archivo = null)
    {
        var contenido = new ByteArrayContent(archivo ?? Archivos.Pdf);
        contenido.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return new MultipartFormDataContent
        {
            { new StringContent(email), "Email" },
            { new StringContent(clave), "Password" },
            { contenido, "Comprobante", "boleta-nueva.pdf" },
        };
    }

    private T DeBd<T>(Func<ProviEmplea.Data.ApplicationDbContext, T> consulta)
    {
        T valor = default!;
        _app.EnBd(db => valor = consulta(db));
        return valor;
    }

    private int Comprobantes() => DeBd(db => db.ComprobantesResidencia.Count(c => c.UsuarioId == _usuarioId));

    private string Estado() => DeBd(db => db.Usuarios.Single(u => u.Id == _usuarioId).EstadoValidacion);

    // Entrada: vecino rechazado, credenciales correctas y un PDF. Acción: POST. Resultado: 200, cuenta en
    // Pendiente, comprobante guardado en disco y en BD, fila de auditoría y el login vuelve a funcionar.
    [Fact]
    public async Task Rechazado_sube_comprobante_y_vuelve_a_pendiente()
    {
        var respuesta = await _cliente.PostAsync(Ruta, Formulario());

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Pendiente", cuerpo.GetProperty("estadoValidacion").GetString());
        Assert.Equal(EstadosValidacion.Pendiente, Estado());
        Assert.Equal(1, Comprobantes());
        Assert.Single(Directory.GetFiles(_app.DirectorioComprobantes));
        Assert.True(DeBd(db => db.AuditoriaAccesoDatos.Any(a =>
            a.ActorUsuarioId == _usuarioId && a.Recurso == "Comprobante" && a.Accion == "Rectificacion")));

        var login = await _cliente.PostAsJsonAsync("/api/auth/login", new { email = Email, password = Clave });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    // Entrada: contraseña errónea o correo inexistente. Acción: POST. Resultado: 401 con el mismo mensaje
    // genérico del login, sin guardar nada ni cambiar el estado.
    [Theory]
    [InlineData(Email, "OtraClave2026!")]
    [InlineData("nadie@comprobante.invalid", Clave)]
    public async Task Credenciales_invalidas_responden_401_sin_cambios(string email, string clave)
    {
        var respuesta = await _cliente.PostAsync(Ruta, Formulario(email, clave));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Contains("Correo o contraseña incorrectos", await respuesta.Content.ReadAsStringAsync());
        Assert.Equal(EstadosValidacion.Rechazada, Estado());
        Assert.Equal(0, Comprobantes());
        Assert.Empty(Directory.GetFiles(_app.DirectorioComprobantes));
    }

    // Entrada: cuenta aprobada o pendiente. Acción: POST con credenciales correctas. Resultado: 409; solo
    // un rechazado puede reenviar (el resto inicia sesión) y la cuenta no cambia de estado.
    [Theory]
    [InlineData(EstadosValidacion.Aprobada)]
    [InlineData(EstadosValidacion.Pendiente)]
    public async Task Cuenta_no_rechazada_responde_409(string estado)
    {
        _app.EnBd(db => { db.Usuarios.Single(u => u.Id == _usuarioId).EstadoValidacion = estado; db.SaveChanges(); });

        var respuesta = await _cliente.PostAsync(Ruta, Formulario());

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal(estado, Estado());
        Assert.Equal(0, Comprobantes());
    }

    // Entrada: un ejecutable con extensión .pdf. Acción: POST. Resultado: 400 en Comprobante (se valida
    // por los primeros bytes, igual que en el registro); la cuenta sigue rechazada.
    [Fact]
    public async Task Archivo_no_permitido_responde_400()
    {
        var respuesta = await _cliente.PostAsync(Ruta, Formulario(archivo: Archivos.ExeDisfrazado));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(problema.GetProperty("errors").TryGetProperty("Comprobante", out _));
        Assert.Equal(EstadosValidacion.Rechazada, Estado());
        Assert.Empty(Directory.GetFiles(_app.DirectorioComprobantes));
    }

    // Entrada: 11 intentos en un minuto. Acción: POST con clave errónea. Resultado: el undécimo
    // responde 429; la ruta comparte el límite del login contra la fuerza bruta de contraseñas.
    [Fact]
    public async Task Mas_de_10_intentos_por_minuto_responden_429()
    {
        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await _cliente.PostAsync(Ruta, Formulario(clave: "x"))).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await _cliente.PostAsync(Ruta, Formulario(clave: "x"))).StatusCode);
    }

    // Entrada: una empresa rechazada con credenciales correctas. Acción: POST. Resultado: 401; el
    // reenvío es solo para vecinos (la empresa se valida con la OMIL).
    [Fact]
    public async Task Empresa_no_puede_usar_el_reenvio()
    {
        _app.CrearUsuario("empresa@comprobante.invalid", Clave, tipo: "Empresa", estado: EstadosValidacion.Rechazada);

        var respuesta = await _cliente.PostAsync(Ruta, Formulario("empresa@comprobante.invalid"));

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }
}
