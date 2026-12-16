using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>POST /api/auth/login: emisión del token y respuestas que no filtran información.</summary>
public sealed class AuthApiTests : IDisposable
{
    private const string Ruta = "/api/auth/login";
    private const string Clave = "Clave2026!";

    private readonly ApiFactory _app = new();
    private readonly HttpClient _cliente;

    public AuthApiTests() => _cliente = _app.CreateClient();

    public void Dispose() => _app.Dispose();

    private Task<HttpResponseMessage> Login(string email, string password) =>
        _cliente.PostAsJsonAsync(Ruta, new { email, password });

    [Fact]
    public async Task Credenciales_validas_devuelven_token_con_id_y_rol_sin_PII()
    {
        var id = _app.CrearUsuario("vecina@test.cl", Clave);

        var respuesta = await Login("VECINA@test.cl", Clave);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var sesion = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(id, sesion.GetProperty("usuarioId").GetInt32());
        Assert.Equal("Vecino", sesion.GetProperty("tipoUsuario").GetString());
        Assert.Equal("Pendiente", sesion.GetProperty("estadoValidacion").GetString());

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(sesion.GetProperty("token").GetString());
        Assert.Equal(id.ToString(), jwt.Subject);
        Assert.Equal("Vecino", jwt.Claims.Single(c => c.Type == "role").Value);
        Assert.Equal("ProviEmplea", jwt.Issuer);
        Assert.True(jwt.ValidTo > DateTime.UtcNow.AddMinutes(50));
        Assert.DoesNotContain(jwt.Claims, c => c.Value.Contains("vecina@test.cl") || c.Value.Contains("María"));
    }

    [Fact]
    public async Task Clave_incorrecta_y_correo_inexistente_responden_igual()
    {
        _app.CrearUsuario("vecina@test.cl", Clave);

        var claveMala = await Login("vecina@test.cl", "otra-clave");
        var correoInexistente = await Login("nadie@test.cl", Clave);

        Assert.Equal(HttpStatusCode.Unauthorized, claveMala.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, correoInexistente.StatusCode);
        var detalle1 = (await claveMala.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
        var detalle2 = (await correoInexistente.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
        Assert.Equal("Correo o contraseña incorrectos.", detalle1);
        Assert.Equal(detalle1, detalle2);
    }

    [Fact]
    public async Task Cuenta_desactivada_responde_401_generico()
    {
        _app.CrearUsuario("inactiva@test.cl", Clave, activo: false);

        var respuesta = await Login("inactiva@test.cl", Clave);

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    // Entrada: token emitido antes de desactivar la cuenta. Acción: cualquier endpoint autenticado.
    // Resultado: 401 en el acto, sin esperar el vencimiento del token (BL-99, PB_20 A6).
    [Fact]
    public async Task Token_de_cuenta_desactivada_deja_de_servir_de_inmediato()
    {
        _app.CrearUsuario("baja@test.cl", Clave, estado: "Aprobada");
        using var cliente = await _app.ClienteAutenticadoAsync("baja@test.cl", Clave);
        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/api/consentimientos/me")).StatusCode);

        _app.EnBd(db => { db.Usuarios.Single(u => u.Email == "baja@test.cl").Activo = false; db.SaveChanges(); });

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/consentimientos/me")).StatusCode);
    }

    [Fact]
    public async Task Cuenta_rechazada_con_clave_correcta_responde_403()
    {
        _app.CrearUsuario("rechazada@test.cl", Clave, estado: "Rechazada");

        var rechazo = await Login("rechazada@test.cl", Clave);
        Assert.Equal(HttpStatusCode.Forbidden, rechazo.StatusCode);
        // El front muestra "Subir nuevo comprobante" según este título (Login.jsx).
        Assert.Contains("\"title\":\"Cuenta rechazada\"", await rechazo.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login("rechazada@test.cl", "mala-clave")).StatusCode);
    }

    [Fact]
    public async Task Mas_de_10_intentos_por_minuto_responden_429()
    {
        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await Login("nadie@test.cl", "x")).StatusCode);

        var bloqueado = await Login("nadie@test.cl", "x");
        Assert.Equal(HttpStatusCode.TooManyRequests, bloqueado.StatusCode);
        // El front muestra `detail`; sin él caía en "Correo o contraseña incorrectos".
        Assert.Contains("Demasiados intentos", await bloqueado.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Token_alterado_es_rechazado()
    {
        _app.CrearUsuario("vecina@test.cl", Clave);
        var cliente = await _app.ClienteAutenticadoAsync("vecina@test.cl", Clave);
        var token = cliente.DefaultRequestHeaders.Authorization!.Parameter!;

        // Cambiar un carácter del medio de la firma invalida el token. El último no sirve:
        // en base64url lleva 2 bits de relleno y algunos cambios no alteran la firma decodificada.
        var i = token.LastIndexOf('.') + (token.Length - token.LastIndexOf('.')) / 2;
        var alterado = token[..i] + (token[i] == 'A' ? 'B' : 'A') + token[(i + 1)..];
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", alterado);

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/vecinos/me/perfil")).StatusCode);
    }

    // Entrada: vecino y administrador de empresa con sesión. Acción: GET /api/auth/sesion.
    // Resultado: nombre y rol (y razón social y rol de empresa si corresponde), sin auditar la consulta.
    [Fact]
    public async Task Sesion_devuelve_nombre_y_rol_sin_auditar()
    {
        _app.CrearUsuario("vecina@test.cl", Clave, estado: "Aprobada", nombre: "Camila Fuentes");
        int empresaId = 0;
        _app.EnBd(db => empresaId = DatosPrueba.CrearEmpresa(db, DatosPrueba.SembrarRubros(db), "rrhh@andes.cl", "76543210-3", aprobada: true));
        using var vecina = await _app.ClienteAutenticadoAsync("vecina@test.cl", Clave);
        using var empresa = await _app.ClienteAutenticadoAsync("rrhh@andes.cl", "Clave2026!");

        var sesionVecina = await vecina.GetFromJsonAsync<JsonElement>("/api/auth/sesion");
        var sesionEmpresa = await empresa.GetFromJsonAsync<JsonElement>("/api/auth/sesion");

        Assert.Equal("Camila Fuentes", sesionVecina.GetProperty("nombreCompleto").GetString());
        Assert.Equal("Vecino", sesionVecina.GetProperty("tipoUsuario").GetString());
        Assert.Equal(JsonValueKind.Null, sesionVecina.GetProperty("razonSocial").ValueKind);
        Assert.Equal("Empresa", sesionEmpresa.GetProperty("tipoUsuario").GetString());
        Assert.Equal("Empresa 76543210-3", sesionEmpresa.GetProperty("razonSocial").GetString());
        Assert.Equal("Administrador", sesionEmpresa.GetProperty("rolEmpresa").GetString());
        _app.EnBd(db => Assert.Empty(db.AuditoriaAccesoDatos));
    }

    [Fact]
    public async Task Sesion_sin_token_o_de_cuenta_desactivada_responde_401()
    {
        _app.CrearUsuario("baja@test.cl", Clave, estado: "Aprobada");
        using var cliente = await _app.ClienteAutenticadoAsync("baja@test.cl", Clave);
        _app.EnBd(db => { db.Usuarios.Single(u => u.Email == "baja@test.cl").Activo = false; db.SaveChanges(); });

        Assert.Equal(HttpStatusCode.Unauthorized, (await _cliente.GetAsync("/api/auth/sesion")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/auth/sesion")).StatusCode);
    }
}
