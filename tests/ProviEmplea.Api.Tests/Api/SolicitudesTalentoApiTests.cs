using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Data;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Api;

public sealed class SolicitudesTalentoApiTests : IDisposable
{
    private const string Ruta = "/api/empresas/me/solicitudes-talento";
    private const string Clave = "Clave2026!";
    private readonly ApiFactory _app = new();
    private readonly string _codigoTalento;

    public SolicitudesTalentoApiTests()
    {
        _app.SembrarComunas();
        var rubro = _app.SembrarRubros();
        string codigo = "";
        _app.EnBd(db =>
        {
            codigo = DatosPrueba.CrearVecinoConPerfil(
                db, "talento@solicitudes.invalid", "Analista", "Universitaria", 4,
                "C#, SQL", "Inglés", 900_000);
            CrearEmpresa(db, rubro, "empresa1@solicitudes.invalid", "S-EMP-1", aprobada: true);
            CrearEmpresa(db, rubro, "empresa2@solicitudes.invalid", "S-EMP-2", aprobada: true);
            CrearEmpresa(db, rubro, "pendiente@solicitudes.invalid", "S-EMP-3", aprobada: false);
        });
        _codigoTalento = codigo;
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Solicitud_se_registra_pendiente_omil_sin_exponer_datos_personales()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");

        var respuesta = await empresa.PostAsJsonAsync(Ruta, new { codigosTalento = new[] { _codigoTalento } });

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var texto = await respuesta.Content.ReadAsStringAsync();
        Assert.DoesNotContain("talento@solicitudes.invalid", texto);
        var solicitud = (await respuesta.Content.ReadFromJsonAsync<JsonElement>())[0];
        Assert.Equal(_codigoTalento, solicitud.GetProperty("codigoTalento").GetString());
        Assert.Equal("Pendiente OMIL", solicitud.GetProperty("estado").GetString());
        Assert.True(solicitud.GetProperty("procesoActivo").GetBoolean());
        _app.EnBd(db => Assert.Single(db.SolicitudesTalento));
    }

    [Fact]
    public async Task Empresa_no_puede_repetir_talento_mientras_su_proceso_sigue_activo()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");
        var datos = new { codigosTalento = new[] { _codigoTalento } };
        Assert.Equal(HttpStatusCode.Created, (await empresa.PostAsJsonAsync(Ruta, datos)).StatusCode);

        var repetida = await empresa.PostAsJsonAsync(Ruta, datos);

        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
        _app.EnBd(db => Assert.Single(db.SolicitudesTalento));
    }

    [Fact]
    public async Task Otra_empresa_puede_solicitar_el_mismo_talento()
    {
        using var primera = await EmpresaAsync("empresa1@solicitudes.invalid");
        using var segunda = await EmpresaAsync("empresa2@solicitudes.invalid");
        var datos = new { codigosTalento = new[] { _codigoTalento } };

        Assert.Equal(HttpStatusCode.Created, (await primera.PostAsJsonAsync(Ruta, datos)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await segunda.PostAsJsonAsync(Ruta, datos)).StatusCode);

        _app.EnBd(db => Assert.Equal(2, db.SolicitudesTalento.Count()));
    }

    [Fact]
    public async Task Puede_volver_a_solicitar_el_talento_tras_finalizar_el_proceso()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");
        var datos = new { codigosTalento = new[] { _codigoTalento } };
        Assert.Equal(HttpStatusCode.Created, (await empresa.PostAsJsonAsync(Ruta, datos)).StatusCode);
        _app.EnBd(db =>
        {
            var solicitud = db.SolicitudesTalento.Single();
            solicitud.ProcesoActivo = false;
            db.SaveChanges();
        });

        var nueva = await empresa.PostAsJsonAsync(Ruta, datos);

        Assert.Equal(HttpStatusCode.Created, nueva.StatusCode);
        _app.EnBd(db => Assert.Equal(2, db.SolicitudesTalento.Count()));
    }

    [Fact]
    public async Task Empresa_no_aprobada_no_puede_solicitar_informacion()
    {
        using var empresa = await EmpresaAsync("pendiente@solicitudes.invalid");

        var respuesta = await empresa.PostAsJsonAsync(
            Ruta, new { codigosTalento = new[] { _codigoTalento } });

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
    }

    [Fact]
    public async Task Lote_con_codigo_no_disponible_no_registra_solicitudes_parciales()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");

        var respuesta = await empresa.PostAsJsonAsync(
            Ruta, new { codigosTalento = new[] { _codigoTalento, "TAL-999999" } });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        _app.EnBd(db => Assert.Empty(db.SolicitudesTalento));
    }

    private async Task<HttpClient> EmpresaAsync(string email) =>
        await _app.ClienteAutenticadoAsync(email, Clave);

    private static void CrearEmpresa(
        ApplicationDbContext db, int rubro, string email, string rut, bool aprobada)
    {
        var usuarioId = DatosPrueba.CrearUsuario(
            db, email, Clave, tipo: "Empresa", estado: aprobada ? "Aprobada" : "Pendiente");
        var empresa = new Empresa
        {
            UsuarioId = usuarioId,
            RutEmpresa = rut,
            RazonSocial = $"Empresa {rut}",
            SectorIndustrialId = rubro,
            EstadoValidacion = aprobada ? "Aprobada" : "Pendiente",
        };
        db.Empresas.Add(empresa);
        db.SaveChanges();
        db.UsuariosEmpresa.Add(new UsuarioEmpresa
        {
            UsuarioId = usuarioId,
            EmpresaId = empresa.Id,
            Rol = RolesEmpresa.Administrador,
        });
        db.SaveChanges();
    }
}
