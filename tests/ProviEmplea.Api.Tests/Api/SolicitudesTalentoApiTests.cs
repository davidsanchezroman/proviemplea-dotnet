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
            DatosPrueba.CrearEmpresa(db, rubro, "empresa1@solicitudes.invalid", "S-EMP-1", aprobada: true);
            DatosPrueba.CrearEmpresa(db, rubro, "empresa2@solicitudes.invalid", "S-EMP-2", aprobada: true);
            DatosPrueba.CrearEmpresa(db, rubro, "pendiente@solicitudes.invalid", "S-EMP-3", aprobada: false);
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

    // Validación del lote (PB_12): entrada / acción / resultado documentados en cada caso.

    [Theory]
    [InlineData(false)]   // mismo código dos veces
    [InlineData(true)]    // mismo código, una vez con espacios alrededor
    public async Task Codigos_repetidos_en_el_lote_se_rechazan_sin_registrar_nada(bool conEspacios)
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");
        var segundo = conEspacios ? $"  {_codigoTalento} " : _codigoTalento;

        var respuesta = await empresa.PostAsJsonAsync(Ruta, new { codigosTalento = new[] { _codigoTalento, segundo } });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("No repitas", await ErrorDeCodigosAsync(respuesta));
        _app.EnBd(db => Assert.Empty(db.SolicitudesTalento));
    }

    [Theory]
    [InlineData("")]
    [InlineData("TAL-12")]
    [InlineData("tal-000001")]
    [InlineData("TAL-000000")]
    [InlineData("TAL-+00001")]
    public async Task Codigo_en_blanco_o_con_formato_invalido_se_rechaza(string codigo)
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");

        var respuesta = await empresa.PostAsJsonAsync(Ruta, new { codigosTalento = new[] { _codigoTalento, codigo } });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("códigos de talento válidos", await ErrorDeCodigosAsync(respuesta));
        _app.EnBd(db => Assert.Empty(db.SolicitudesTalento));
    }

    [Fact]
    public async Task Lista_vacia_o_ausente_se_rechaza()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");

        var vacia = await empresa.PostAsJsonAsync(Ruta, new { codigosTalento = Array.Empty<string>() });
        var ausente = await empresa.PostAsJsonAsync(Ruta, new { });

        // Lo rechaza el DTO (MinLength y miembro required, este al deserializar); la regla del
        // servicio se prueba en SolicitudTalentoServiceTests.
        Assert.Equal(HttpStatusCode.BadRequest, vacia.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ausente.StatusCode);
        Assert.True((await Json(vacia)).GetProperty("errors").TryGetProperty("CodigosTalento", out _));
        _app.EnBd(db => Assert.Empty(db.SolicitudesTalento));
    }

    [Fact]
    public async Task Lote_de_51_talentos_disponibles_supera_el_limite()
    {
        // Los 51 existen en la vitrina: el único motivo de rechazo es el límite.
        var codigos = CrearTalentosDisponibles(51);
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");

        var respuesta = await empresa.PostAsJsonAsync(Ruta, new { codigosTalento = codigos });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.True((await Json(respuesta)).GetProperty("errors").TryGetProperty("CodigosTalento", out _));
        _app.EnBd(db => Assert.Empty(db.SolicitudesTalento));
    }

    [Fact]
    public async Task Lote_de_50_talentos_disponibles_se_registra_completo()
    {
        var codigos = CrearTalentosDisponibles(50);
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");

        var respuesta = await empresa.PostAsJsonAsync(Ruta, new { codigosTalento = codigos });

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.Equal(50, (await Json(respuesta)).GetArrayLength());
        _app.EnBd(db => Assert.Equal(50, db.SolicitudesTalento.Count(s => s.Estado == EstadosSolicitudTalento.PendienteOmil)));
    }

    [Fact]
    public async Task Codigo_con_espacios_alrededor_se_registra_normalizado()
    {
        using var empresa = await EmpresaAsync("empresa1@solicitudes.invalid");

        var respuesta = await empresa.PostAsJsonAsync(Ruta, new { codigosTalento = new[] { $"  {_codigoTalento}  " } });

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.Equal(_codigoTalento, (await Json(respuesta))[0].GetProperty("codigoTalento").GetString());
    }

    [Fact]
    public async Task Vecino_ni_admin_pueden_crear_solicitudes_y_sin_token_responde_401()
    {
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);
        using var admin = await AdminAsync();
        using var anonimo = _app.CreateClient();
        var datos = new { codigosTalento = new[] { _codigoTalento } };

        Assert.Equal(HttpStatusCode.Forbidden, (await vecino.PostAsJsonAsync(Ruta, datos)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PostAsJsonAsync(Ruta, datos)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.PostAsJsonAsync(Ruta, datos)).StatusCode);
        _app.EnBd(db => Assert.Empty(db.SolicitudesTalento));
    }

    /// <summary>El talento del constructor más (cantidad - 1) vecinos aprobados con perfil.</summary>
    private List<string> CrearTalentosDisponibles(int cantidad)
    {
        var codigos = new List<string> { _codigoTalento };
        _app.EnBd(db =>
        {
            for (var i = 1; i < cantidad; i++)
                codigos.Add(DatosPrueba.CrearVecinoConPerfil(
                    db, $"lote{i}@solicitudes.invalid", "Analista", "Universitaria", 2, "SQL", null, null));
        });
        return codigos;
    }

    private static async Task<string> ErrorDeCodigosAsync(HttpResponseMessage respuesta)
    {
        var errores = (await Json(respuesta)).GetProperty("errors");
        return string.Join(" ", errores.GetProperty("CodigosTalento").EnumerateArray().Select(e => e.GetString()));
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
}
