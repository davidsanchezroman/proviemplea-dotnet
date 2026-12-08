using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>PUT /api/usuarios/me/contrasena: la cuenta autenticada cambia su contraseña verificando la actual.</summary>
public sealed class CambioContrasenaApiTests : IDisposable
{
    private const string Ruta = "/api/usuarios/me/contrasena";
    private const string Clave = "Clave2026!";
    private const string Nueva = "NuevaClave2026!";

    private readonly ApiFactory _app = new();

    public CambioContrasenaApiTests() => _app.SembrarComunas();

    public void Dispose() => _app.Dispose();

    private Task<HttpResponseMessage> Login(string email, string clave) =>
        _app.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = clave });

    private static async Task<string[]> Errores(HttpResponseMessage r, string campo) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").GetProperty(campo)
            .EnumerateArray().Select(e => e.GetString()!).ToArray();

    // Entrada: cuenta de cada rol con su contraseña. Acción: PUT con la actual correcta y una nueva válida.
    // Resultado: 204; la contraseña antigua deja de servir, la nueva inicia sesión y queda auditado.
    [Theory]
    [InlineData("Vecino")]
    [InlineData("Empresa")]
    [InlineData("AdminOMIL")]
    public async Task Cada_rol_cambia_su_contrasena(string tipo)
    {
        var email = $"{tipo.ToLowerInvariant()}@clave.invalid";
        var id = _app.CrearUsuario(email, Clave, tipo: tipo, estado: "Aprobada");
        using var cliente = await _app.ClienteAutenticadoAsync(email, Clave);

        var respuesta = await cliente.PutAsJsonAsync(Ruta, new { contrasenaActual = Clave, contrasenaNueva = Nueva });

        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(email, Clave)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Login(email, Nueva)).StatusCode);
        _app.EnBd(db => Assert.Contains(db.AuditoriaAccesoDatos, a =>
            a.ActorUsuarioId == id && a.Recurso == "Credenciales" && a.Accion == "Modificacion"));
    }

    // Entrada: contraseña actual errónea. Acción: PUT. Resultado: 400 en ContrasenaActual y la clave no cambia.
    [Fact]
    public async Task Contrasena_actual_incorrecta_responde_400()
    {
        _app.CrearUsuario("vecina@clave.invalid", Clave, estado: "Aprobada");
        using var cliente = await _app.ClienteAutenticadoAsync("vecina@clave.invalid", Clave);

        var respuesta = await cliente.PutAsJsonAsync(Ruta, new { contrasenaActual = "OtraClave2026!", contrasenaNueva = Nueva });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.NotEmpty(await Errores(respuesta, "ContrasenaActual"));
        Assert.Equal(HttpStatusCode.OK, (await Login("vecina@clave.invalid", Clave)).StatusCode);
    }

    // Entrada: nueva demasiado corta o igual a la actual. Acción: PUT. Resultado: 400 en ContrasenaNueva.
    [Theory]
    [InlineData("corta1")]
    [InlineData(Clave)]
    public async Task Contrasena_nueva_invalida_responde_400(string nueva)
    {
        _app.CrearUsuario("vecina@clave.invalid", Clave, estado: "Aprobada");
        using var cliente = await _app.ClienteAutenticadoAsync("vecina@clave.invalid", Clave);

        var respuesta = await cliente.PutAsJsonAsync(Ruta, new { contrasenaActual = Clave, contrasenaNueva = nueva });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.NotEmpty(await Errores(respuesta, "ContrasenaNueva"));
    }

    // Entrada: sin token. Acción: PUT. Resultado: 401.
    [Fact]
    public async Task Sin_sesion_responde_401()
    {
        var respuesta = await _app.CreateClient().PutAsJsonAsync(Ruta, new { contrasenaActual = Clave, contrasenaNueva = Nueva });

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // Entrada: cuenta desactivada con un token aún vigente. Acción: PUT. Resultado: 401 (el token deja de
    // servir al desactivar la cuenta, PB_20 A6) y la clave no cambia.
    [Fact]
    public async Task Cuenta_desactivada_no_puede_cambiarla()
    {
        _app.CrearUsuario("vecina@clave.invalid", Clave, estado: "Aprobada");
        using var cliente = await _app.ClienteAutenticadoAsync("vecina@clave.invalid", Clave);
        _app.EnBd(db => { db.Usuarios.Single(u => u.Email == "vecina@clave.invalid").Activo = false; db.SaveChanges(); });

        var respuesta = await cliente.PutAsJsonAsync(Ruta, new { contrasenaActual = Clave, contrasenaNueva = Nueva });

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // Entrada: 10 logins fallidos desde la misma IP (otras personas detrás del mismo proxy o red).
    // Acción: una cuenta con sesión cambia su contraseña. Resultado: 204; el límite del login no la
    // bloquea (BL-104).
    [Fact]
    public async Task Logins_fallidos_de_otros_no_bloquean_el_cambio()
    {
        _app.CrearUsuario("vecina@clave.invalid", Clave, estado: "Aprobada");
        using var cliente = await _app.ClienteAutenticadoAsync("vecina@clave.invalid", Clave);
        for (var i = 0; i < 10; i++) await Login("nadie@clave.invalid", "Incorrecta2026!");

        var respuesta = await cliente.PutAsJsonAsync(Ruta, new { contrasenaActual = Clave, contrasenaNueva = Nueva });

        Assert.Equal(HttpStatusCode.NoContent, respuesta.StatusCode);
    }

    // Entrada: una cuenta prueba 10 contraseñas actuales erróneas en un minuto. Acción: un intento más.
    // Resultado: 429 para esa cuenta; otra cuenta en la misma IP sigue pudiendo cambiar la suya.
    [Fact]
    public async Task El_limite_es_por_cuenta()
    {
        _app.CrearUsuario("vecina@clave.invalid", Clave, estado: "Aprobada");
        _app.CrearUsuario("vecino@clave.invalid", Clave, estado: "Aprobada");
        using var atacante = await _app.ClienteAutenticadoAsync("vecina@clave.invalid", Clave);
        using var otro = await _app.ClienteAutenticadoAsync("vecino@clave.invalid", Clave);
        var erronea = new { contrasenaActual = "Incorrecta2026!", contrasenaNueva = Nueva };
        for (var i = 0; i < 10; i++) await atacante.PutAsJsonAsync(Ruta, erronea);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await atacante.PutAsJsonAsync(Ruta, erronea)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await otro.PutAsJsonAsync(Ruta, new { contrasenaActual = Clave, contrasenaNueva = Nueva })).StatusCode);
    }
}
