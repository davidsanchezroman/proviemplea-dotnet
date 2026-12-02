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
    private const string EmailVecino = "talento@solicitudes.invalid";
    private const string EmailAdmin = "admin@omil.solicitudes.invalid";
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
                db, EmailVecino, "Analista", "Universitaria", 4,
                "C#, SQL", "Inglés", 900_000, nombre: "Vecino Contacto");
            var vecino = db.Usuarios.Single(u => u.Email == EmailVecino);
            vecino.Telefono = "+56912345678";
            vecino.Direccion = "Dirección confidencial";
            CrearEmpresa(db, rubro, "empresa1@solicitudes.invalid", "S-EMP-1", aprobada: true);
            CrearEmpresa(db, rubro, "empresa2@solicitudes.invalid", "S-EMP-2", aprobada: true);
            CrearEmpresa(db, rubro, "pendiente@solicitudes.invalid", "S-EMP-3", aprobada: false);
            DatosPrueba.CrearUsuario(
                db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada", nombre: "Admin OMIL");
            db.SaveChanges();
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
            solicitud.Estado = EstadosSolicitudTalento.Cerrada;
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

    [Fact]
    public async Task Admin_omil_autoriza_y_audita_la_liberacion_de_contacto_a_la_empresa()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");
        using var admin = await AdminAsync();
        var solicitudId = await CrearSolicitudAsync(empresa);
        var rutaContacto = $"{Ruta}/{solicitudId}/contacto";

        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync(rutaContacto)).StatusCode);
        var autorizacion = await admin.PatchAsync(
            $"/api/admin/solicitudes-talento/{solicitudId}/autorizar", content: null);

        Assert.Equal(HttpStatusCode.OK, autorizacion.StatusCode);
        var solicitud = await Json(autorizacion);
        Assert.Equal("Autorizada", solicitud.GetProperty("estado").GetString());
        Assert.True(solicitud.GetProperty("procesoActivo").GetBoolean());
        Assert.True(solicitud.GetProperty("fechaAutorizacionUtc").GetDateTimeOffset() <= DateTimeOffset.UtcNow);

        var contacto = await empresa.GetAsync(rutaContacto);

        Assert.Equal(HttpStatusCode.OK, contacto.StatusCode);
        var datos = await Json(contacto);
        Assert.Equal(_codigoTalento, datos.GetProperty("codigoTalento").GetString());
        Assert.Equal("Vecino Contacto", datos.GetProperty("nombreCompleto").GetString());
        Assert.Equal(EmailVecino, datos.GetProperty("email").GetString());
        Assert.Equal("+56912345678", datos.GetProperty("telefono").GetString());
        Assert.Equal(
            ["codigoTalento", "nombreCompleto", "email", "telefono"],
            datos.EnumerateObject().Select(p => p.Name));

        _app.EnBd(db =>
        {
            var registrada = Assert.Single(db.SolicitudesTalento);
            Assert.Equal(EstadosSolicitudTalento.Autorizada, registrada.Estado);
            Assert.True(registrada.ProcesoActivo);
            Assert.Contains(db.AuditoriaAccesoDatos, a =>
                a.ActorRol == "AdminOMIL"
                && a.Accion == "AutorizacionContacto"
                && a.Recurso == "SolicitudTalento"
                && a.RecursoId == solicitudId.ToString()
                && a.Finalidad == "LiberacionContactoEmpresa");
            Assert.Contains(db.AuditoriaAccesoDatos, a =>
                a.ActorRol == "Empresa"
                && a.Accion == "ConsultaContactoAutorizado"
                && a.Recurso == "SolicitudTalento"
                && a.RecursoId == solicitudId.ToString()
                && a.Finalidad == "SolicitudContactoEmpresa");
        });
    }

    [Fact]
    public async Task Empresa_no_puede_autorizar_ni_consultar_contacto_sin_autorizacion_omil()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");
        var solicitudId = await CrearSolicitudAsync(empresa);

        var respuesta = await empresa.PatchAsync(
            $"/api/admin/solicitudes-talento/{solicitudId}/autorizar", content: null);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        _app.EnBd(db => Assert.Equal(EstadosSolicitudTalento.PendienteOmil,
            Assert.Single(db.SolicitudesTalento).Estado));
    }

    [Fact]
    public async Task No_se_puede_autorizar_dos_veces_la_misma_solicitud()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");
        using var admin = await AdminAsync();
        var solicitudId = await CrearSolicitudAsync(empresa);
        var ruta = $"/api/admin/solicitudes-talento/{solicitudId}/autorizar";
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsync(ruta, content: null)).StatusCode);

        var repetida = await admin.PatchAsync(ruta, content: null);

        Assert.Equal(HttpStatusCode.Conflict, repetida.StatusCode);
        _app.EnBd(db => Assert.Single(db.AuditoriaAccesoDatos.Where(a =>
            a.Accion == "AutorizacionContacto" && a.RecursoId == solicitudId.ToString())));
    }

    [Fact]
    public async Task Otra_empresa_no_puede_consultar_el_contacto_de_una_solicitud_ajena()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");
        using var otraEmpresa = await EmpresaAsync("empresa2@solicitudes.invalid");
        using var admin = await AdminAsync();
        var solicitudId = await CrearSolicitudAsync(empresa);
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsync(
            $"/api/admin/solicitudes-talento/{solicitudId}/autorizar", content: null)).StatusCode);

        var respuesta = await otraEmpresa.GetAsync($"{Ruta}/{solicitudId}/contacto");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        _app.EnBd(db => Assert.DoesNotContain(db.AuditoriaAccesoDatos, a =>
            a.Accion == "ConsultaContactoAutorizado" && a.ActorRol == "Empresa"));
    }

    [Fact]
    public async Task No_se_autoriza_si_el_vecino_revoco_el_consentimiento()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");
        using var admin = await AdminAsync();
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);
        var solicitudId = await CrearSolicitudAsync(empresa);
        var revocacion = await vecino.PutAsJsonAsync(
            "/api/consentimientos/me/datos-personales", new { acepta = false });
        Assert.Equal(HttpStatusCode.OK, revocacion.StatusCode);

        var autorizacion = await admin.PatchAsync(
            $"/api/admin/solicitudes-talento/{solicitudId}/autorizar", content: null);

        Assert.Equal(HttpStatusCode.Conflict, autorizacion.StatusCode);
        _app.EnBd(db =>
        {
            Assert.Equal(EstadosSolicitudTalento.PendienteOmil, Assert.Single(db.SolicitudesTalento).Estado);
            Assert.Empty(db.AuditoriaAccesoDatos.Where(a => a.Accion == "AutorizacionContacto"));
        });
    }

    private async Task<HttpClient> EmpresaAsync(string email) =>
        await _app.ClienteAutenticadoAsync(email, Clave);

    private Task<HttpClient> AdminAsync() => _app.ClienteAutenticadoAsync(EmailAdmin, Clave);

    private async Task<int> CrearSolicitudAsync(HttpClient empresa)
    {
        var respuesta = await empresa.PostAsJsonAsync(
            Ruta, new { codigosTalento = new[] { _codigoTalento } });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await Json(respuesta))[0].GetProperty("id").GetInt32();
    }

    private static async Task<JsonElement> Json(HttpResponseMessage respuesta) =>
        await respuesta.Content.ReadFromJsonAsync<JsonElement>();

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
