using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// POST /api/admin/empresas y /usuarios/{id}/acceso (T-07). Entrada: empresa atendida en la oficina.
/// Acción: la OMIL la crea con su primer administrador. Resultado: aprobada, con el ejecutivo como autor
/// y las mismas reglas del registro en línea.
/// </summary>
public sealed class AltaEmpresaPresencialApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string EmailAdmin = "admin@omil.altaempresa.invalid";
    private const string EmailRepresentante = "rrhh@nueva-empresa.cl";
    private const string Alta = "/api/admin/empresas";
    private readonly ApiFactory _app = new();
    private readonly int _adminId, _rubroId, _comunaId;

    public AltaEmpresaPresencialApiTests()
    {
        _adminId = _app.CrearUsuario(EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada", nombre: "Ejecutiva OMIL");
        _rubroId = _app.SembrarRubros();
        _comunaId = _app.SembrarComunas();
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Crea_la_empresa_aprobada_con_administrador_auditoria_y_clave_temporal()
    {
        using var admin = await AdminAsync();
        var r = await admin.PostAsJsonAsync(Alta, Empresa());
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.True(r.Headers.CacheControl!.NoStore);
        var alta = await Json(r);
        var id = alta.GetProperty("id").GetInt32();
        var temporal = alta.GetProperty("claveTemporal").GetString()!;

        _app.EnBd(db =>
        {
            var e = db.Empresas.Single(x => x.Id == id);
            var u = db.Usuarios.Single(x => x.Id == e.UsuarioId);
            Assert.Equal(("76123456-0", "Aprobada", "nueva-empresa.cl"), (e.RutEmpresa, e.EstadoValidacion, e.DominioCorreo));
            Assert.Equal(("Empresa", "Aprobada", _adminId, true), (u.TipoUsuario, u.EstadoValidacion, u.CreadoPorAdminId, u.DebeCambiarClave));
            Assert.Equal("Administrador", db.UsuariosEmpresa.Single(m => m.UsuarioId == u.Id).Rol);
            var c = db.Consentimientos.Single(x => x.UsuarioId == u.Id);
            Assert.Equal(("DatosPersonales", "AtencionPresencialOMIL", "Folio 456"), (c.Tipo, c.Origen, c.Respaldo));
            Assert.Single(db.AuditoriaAccesoDatos, a => a.Accion == "Creacion" && a.Recurso == "Empresa"
                && a.ActorUsuarioId == _adminId && a.RecursoId == id.ToString());
        });

        var ficha = await admin.GetFromJsonAsync<JsonElement>($"{Alta}/{id}");
        Assert.Equal("Ejecutiva OMIL", ficha.GetProperty("creadoPor").GetString());
        Assert.Single(ficha.GetProperty("historial").EnumerateArray());
        var usuario = ficha.GetProperty("usuarios").EnumerateArray().Single();
        Assert.Equal(("Ejecutiva OMIL", "Folio 456", "ClaveTemporal"), (usuario.GetProperty("creadoPor").GetString(),
            usuario.GetProperty("respaldoConsentimiento").GetString(), usuario.GetProperty("acceso").GetString()));

        // La empresa no puede operar hasta cambiar la clave; después sí, sin otra validación.
        using var empresa = await _app.ClienteAutenticadoAsync(EmailRepresentante, temporal);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync("/api/empresas/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await empresa.PutAsJsonAsync("/api/usuarios/me/contrasena",
            new { contrasenaActual = temporal, contrasenaNueva = "MiClavePropia1" })).StatusCode);
        var propia = await empresa.GetFromJsonAsync<JsonElement>("/api/empresas/me");
        Assert.Equal("Aprobada", propia.GetProperty("estadoValidacion").GetString());
        Assert.DoesNotContain("Ejecutiva OMIL", await empresa.GetStringAsync("/api/empresas/me/usuarios"));
    }

    [Fact]
    public async Task Regenera_la_clave_solo_mientras_sea_temporal_y_de_esa_empresa()
    {
        using var admin = await AdminAsync();
        var alta = await Json(await admin.PostAsJsonAsync(Alta, Empresa()));
        var id = alta.GetProperty("id").GetInt32();
        int usuarioId = 0, otraId = 0, otroUsuarioId = 0;
        _app.EnBd(db =>
        {
            usuarioId = db.Empresas.Single(e => e.Id == id).UsuarioId;
            otraId = DatosPrueba.CrearEmpresa(db, _rubroId, "admin@otra-empresa.cl", "AE-1", aprobada: true);
            otroUsuarioId = db.Empresas.Single(e => e.Id == otraId).UsuarioId;
        });
        var r = await admin.PostAsync($"{Alta}/{id}/usuarios/{usuarioId}/acceso", null);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.NotEqual(alta.GetProperty("claveTemporal").GetString(), (await Json(r)).GetProperty("claveTemporal").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"{Alta}/{otraId}/usuarios/{usuarioId}/acceso", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{Alta}/{otraId}/usuarios/{otroUsuarioId}/acceso", null)).StatusCode);
    }

    [Fact]
    public async Task Aplica_las_reglas_del_registro_y_solo_para_la_omil()
    {
        using var admin = await AdminAsync();
        foreach (var invalida in new[]
        {
            Empresa(email: "empresa@gmail.com"), Empresa(rut: "76.123.456-1"), Empresa(run: "12.345.678-9"),
            Empresa(respaldo: ""), Empresa(acepta: false), Empresa(rubro: 9999),
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(Alta, invalida)).StatusCode);
        _app.EnBd(db => Assert.Empty(db.Empresas));

        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(Alta, Empresa())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsJsonAsync(Alta, Empresa())).StatusCode);

        _app.CrearUsuario("vecino@altaempresa.invalid", Clave, estado: "Aprobada");
        using var vecino = await _app.ClienteAutenticadoAsync("vecino@altaempresa.invalid", Clave);
        Assert.Equal(HttpStatusCode.Forbidden, (await vecino.PostAsJsonAsync(Alta, Empresa())).StatusCode);
    }

    private Task<HttpClient> AdminAsync() => _app.ClienteAutenticadoAsync(EmailAdmin, Clave);

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private object Empresa(string email = EmailRepresentante, string rut = "76.123.456-0", string run = "12.345.678-5",
        string respaldo = "Folio 456", bool acepta = true, int? rubro = null) => new
    {
        run, nombreCompleto = "Rosa Soto", email, telefono = "+56 2 2345 6789",
        rutEmpresa = rut, razonSocial = "Nueva Empresa SpA", sectorIndustrialId = rubro ?? _rubroId, comunaId = _comunaId,
        tipoEmpresa = "Micro", aceptaTratamientoDatos = acepta, respaldoConsentimiento = respaldo,
    };
}
