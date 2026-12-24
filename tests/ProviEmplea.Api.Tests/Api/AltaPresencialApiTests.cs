using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// POST /api/admin/vecinos y /acceso (T-07). Entrada: persona atendida en la oficina, con y sin correo.
/// Acción: la OMIL crea la cuenta y entrega el acceso. Resultado: cuenta aprobada con el ejecutivo como
/// autor, y una clave temporal que no sirve para nada más que cambiarla.
/// </summary>
public sealed class AltaPresencialApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string EmailAdmin = "admin@omil.alta.invalid";
    private const string EmailVecino = "vecino@alta.invalid";
    private const string Run = "12.345.678-5";
    private const string Alta = "/api/admin/vecinos";
    private readonly ApiFactory _app = new();
    private readonly int _adminId, _vecinoId;

    public AltaPresencialApiTests()
    {
        _adminId = _app.CrearUsuario(EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada", nombre: "Ejecutiva OMIL");
        _vecinoId = _app.CrearUsuario(EmailVecino, Clave, estado: "Aprobada");
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Con_correo_crea_la_cuenta_aprobada_y_auditada_con_clave_temporal()
    {
        using var admin = await AdminAsync();
        var r = await admin.PostAsync(Alta, Formulario(("Email", "Nueva@Alta.invalid"), ("AceptaInclusion", "true"), ("AceptaContactoEmpresas", "true")));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.True(r.Headers.CacheControl!.NoStore);
        var alta = await Json(r);
        var id = alta.GetProperty("id").GetInt32();
        Assert.Matches("^[a-z2-9]{4}-[a-z2-9]{4}-[a-z2-9]{4}$", alta.GetProperty("claveTemporal").GetString());

        _app.EnBd(db =>
        {
            var u = db.Usuarios.Single(x => x.Id == id);
            Assert.Equal(("12345678-5", "nueva@alta.invalid", "Vecino", "Aprobada", _adminId, true),
                (u.Run, u.Email, u.TipoUsuario, u.EstadoValidacion, u.CreadoPorAdminId, u.DebeCambiarClave));
            Assert.NotEqual(alta.GetProperty("claveTemporal").GetString(), u.PasswordHash);
            Assert.Single(db.ComprobantesResidencia, c => c.UsuarioId == id);
            var consentimientos = db.Consentimientos.Where(c => c.UsuarioId == id).ToList();
            Assert.Equal(["ContactoEmpresas", "DatosPersonales", "InclusionLaboral"], consentimientos.Select(c => c.Tipo).Order());
            Assert.All(consentimientos, c => Assert.Equal(("AtencionPresencialOMIL", "Folio 123"), (c.Origen, c.Respaldo)));
            Assert.Single(db.AuditoriaAccesoDatos, a => a.Accion == "Creacion" && a.Recurso == "Vecino"
                && a.ActorUsuarioId == _adminId && a.RecursoId == id.ToString());
        });

        var ficha = await admin.GetFromJsonAsync<JsonElement>($"{Alta}/{id}");
        Assert.Equal("Ejecutiva OMIL", ficha.GetProperty("creadoPor").GetString());
        Assert.Equal("Folio 123", ficha.GetProperty("respaldoConsentimiento").GetString());
        Assert.Equal("ClaveTemporal", ficha.GetProperty("acceso").GetString());
        Assert.Single(ficha.GetProperty("historial").EnumerateArray());
    }

    [Fact]
    public async Task La_clave_temporal_solo_permite_cambiarla()
    {
        using var admin = await AdminAsync();
        var alta = await Json(await admin.PostAsync(Alta, Formulario(("Email", "temporal@alta.invalid"))));
        var temporal = alta.GetProperty("claveTemporal").GetString()!;

        using var persona = await _app.ClienteAutenticadoAsync("temporal@alta.invalid", temporal);
        Assert.Equal(HttpStatusCode.OK, (await persona.GetAsync("/api/auth/sesion")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await persona.GetAsync("/api/comunas")).StatusCode);   // pública
        var bloqueada = await persona.GetAsync("/api/usuarios/me");
        Assert.Equal(HttpStatusCode.Forbidden, bloqueada.StatusCode);
        Assert.Equal("Cambio de contraseña obligatorio", (await Json(bloqueada)).GetProperty("title").GetString());

        var cambio = await persona.PutAsJsonAsync("/api/usuarios/me/contrasena",
            new { contrasenaActual = temporal, contrasenaNueva = "MiClavePropia1" });
        Assert.Equal(HttpStatusCode.NoContent, cambio.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await persona.GetAsync("/api/usuarios/me")).StatusCode);

        // Con clave propia, la OMIL ya no puede reemplazarla.
        Assert.Equal(HttpStatusCode.Conflict,
            (await admin.PostAsync($"{Alta}/{alta.GetProperty("id").GetInt32()}/acceso", null)).StatusCode);
    }

    [Fact]
    public async Task Sin_correo_no_tiene_acceso_hasta_que_se_agrega()
    {
        using var admin = await AdminAsync();
        var r = await admin.PostAsync(Alta, Formulario());
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var alta = await Json(r);
        var id = alta.GetProperty("id").GetInt32();
        Assert.Equal(JsonValueKind.Null, alta.GetProperty("claveTemporal").ValueKind);

        // Dos personas sin correo no chocan entre sí: corregir el RUN de una no da conflicto.
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsync(Alta, Formulario(("Run", "11.111.111-1")))).StatusCode);
        var comunaId = _app.SembrarComunas();
        var otroRun = new { nombreCompleto = "Rosa Soto", comunaId, run = "22.222.222-2", motivo = "RUN mal copiado del carnet." };
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"{Alta}/{id}", otroRun)).StatusCode);

        Assert.Equal("SinAcceso", (await admin.GetFromJsonAsync<JsonElement>($"{Alta}/{id}")).GetProperty("acceso").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{Alta}/{id}/acceso", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"{Alta}?estado=Todos")).StatusCode);

        var conCorreo = new { nombreCompleto = "Rosa Soto", comunaId, email = "rosa@alta.invalid", motivo = "Abrió un correo nuevo." };
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"{Alta}/{id}", conCorreo)).StatusCode);
        var primera = (await Json(await admin.PostAsync($"{Alta}/{id}/acceso", null))).GetProperty("claveTemporal").GetString()!;
        var segunda = (await Json(await admin.PostAsync($"{Alta}/{id}/acceso", null))).GetProperty("claveTemporal").GetString()!;
        using var anonimo = _app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(anonimo, primera)).StatusCode);   // la segunda la reemplaza
        Assert.True((await Json(await Login(anonimo, segunda))).GetProperty("debeCambiarClave").GetBoolean());
        _app.EnBd(db => Assert.Equal(2, db.AuditoriaAccesoDatos.Count(a => a.Accion == "EntregaAcceso" && a.RecursoId == id.ToString())));
    }

    [Theory]
    [InlineData("Run", "12.345.678-9")]
    [InlineData("AceptaTratamientoDatos", "false")]
    [InlineData("RespaldoConsentimiento", "")]
    [InlineData("ComunaId", "9999")]
    [InlineData("Email", "no-es-correo")]
    public async Task Rechaza_datos_invalidos(string campo, string valor)
    {
        using var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(Alta, Formulario((campo, valor)))).StatusCode);
        _app.EnBd(db => Assert.Equal(2, db.Usuarios.Count()));
    }

    [Fact]
    public async Task Exige_comprobante_valido_y_no_duplica_run_ni_correo()
    {
        using var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(Alta, FormularioCon(null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsync(Alta, FormularioCon("texto"u8.ToArray()))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync(Alta, Formulario(("Email", EmailVecino)))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsync(Alta, Formulario())).StatusCode);
        var repetida = await admin.PostAsync(Alta, Formulario());
        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
        Assert.Contains("RUN", (await Json(repetida)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Solo_la_omil_y_nunca_sobre_una_clave_propia()
    {
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);
        Assert.Equal(HttpStatusCode.Forbidden, (await vecino.PostAsync(Alta, Formulario())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await vecino.PostAsync($"{Alta}/{_vecinoId}/acceso", null)).StatusCode);
        using var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{Alta}/{_vecinoId}/acceso", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"{Alta}/{_adminId}/acceso", null)).StatusCode);
    }

    private Task<HttpClient> AdminAsync() => _app.ClienteAutenticadoAsync(EmailAdmin, Clave);

    private static Task<HttpResponseMessage> Login(HttpClient cliente, string clave) =>
        cliente.PostAsJsonAsync("/api/auth/login", new { email = "rosa@alta.invalid", password = clave });

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private MultipartFormDataContent Formulario(params (string Campo, string Valor)[] cambios) => FormularioCon(Archivos.Pdf, cambios);

    private MultipartFormDataContent FormularioCon(byte[]? archivo, params (string Campo, string Valor)[] cambios)
    {
        var campos = new Dictionary<string, string>
        {
            ["Run"] = Run,
            ["NombreCompleto"] = "Rosa Soto",
            ["ComunaId"] = _app.SembrarComunas().ToString(),
            ["AceptaTratamientoDatos"] = "true",
            ["RespaldoConsentimiento"] = "Folio 123",
        };
        foreach (var (campo, valor) in cambios) campos[campo] = valor;
        var form = new MultipartFormDataContent();
        foreach (var (campo, valor) in campos) form.Add(new StringContent(valor), campo);
        if (archivo is null) return form;
        var contenido = new ByteArrayContent(archivo);
        contenido.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(contenido, "Comprobante", "boleta.pdf");
        return form;
    }
}
