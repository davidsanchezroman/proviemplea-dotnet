using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>Panel OMIL (PB_13, RF_06): revisión de comprobantes y aprobación o rechazo de cuentas.</summary>
public sealed class AdminApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string MotivoRechazo = "El comprobante no corresponde a una dirección de Providencia.";

    private readonly ApiFactory _app = new();
    private readonly HttpClient _anonimo;

    public AdminApiTests()
    {
        _anonimo = _app.CreateClient();
        _app.SembrarComunas();
        _app.SembrarRubros();
    }

    public void Dispose() => _app.Dispose();

    private Task<HttpClient> AdminAsync()
    {
        _app.CrearUsuario("omil@proviemplea.test", Clave, tipo: "AdminOMIL", estado: "Aprobada", nombre: "Funcionaria OMIL");
        return _app.ClienteAutenticadoAsync("omil@proviemplea.test", Clave);
    }

    /// <summary>Registra un vecino por la API real (con comprobante PDF) y le crea su perfil.</summary>
    private async Task<int> VecinoRegistradoConPerfilAsync(string email = "maria@test.cl", string run = "12.345.678-5")
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(run), "Run" },
            { new StringContent("María Pérez"), "NombreCompleto" },
            { new StringContent(email), "Email" },
            { new StringContent(Clave), "Password" },
            { new StringContent(_app.SembrarComunas().ToString()), "ComunaId" },
            { new StringContent("true"), "AceptaTratamientoDatos" },
        };
        var pdf = new ByteArrayContent(Archivos.Pdf);
        pdf.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(pdf, "Comprobante", "boleta-luz.pdf");
        var registro = await _anonimo.PostAsync("/api/vecinos/registro", form);
        registro.EnsureSuccessStatusCode();
        var id = (await Json(registro)).GetProperty("id").GetInt32();

        var vecino = await _app.ClienteAutenticadoAsync(email, Clave);
        (await vecino.PutAsJsonAsync("/api/vecinos/me/perfil", new
        {
            carreraOcupacion = "Analista programador", nivelEducacional = "Universitaria", anosExperiencia = 4,
            pretensionRenta = 950000, competencias = new[] { "C#" }, idiomas = Array.Empty<object>(), discapacidadLey21015 = false,
        })).EnsureSuccessStatusCode();
        return id;
    }

    private async Task<(HttpClient admin, int empresaId)> EmpresaRegistradaAsync(
        string email = "admin@andes.cl",
        string run = "11.111.111-1",
        string rutEmpresa = "76.123.456-0",
        string razonSocial = "Andes SpA",
        string emailReclutador = "rrhh@andes.cl",
        string runReclutador = "10.000.013-K")
    {
        int comuna = _app.SembrarComunas(), rubro = _app.SembrarRubros();
        (await _anonimo.PostAsJsonAsync("/api/empresas/registro", new
        {
            run, nombreCompleto = "Ana Representante", email, password = Clave,
            rutEmpresa, razonSocial, sectorIndustrialId = rubro, comunaId = comuna, tipoEmpresa = "Mediana",
            aceptaTratamientoDatos = true,
        })).EnsureSuccessStatusCode();
        var adminEmpresa = await _app.ClienteAutenticadoAsync(email, Clave);
        (await adminEmpresa.PostAsJsonAsync("/api/empresas/me/usuarios",
            new { run = runReclutador, nombreCompleto = "Rodrigo RRHH", email = emailReclutador, password = Clave, aceptaTratamientoDatos = true })).EnsureSuccessStatusCode();
        var empresaId = (await Json(await adminEmpresa.GetAsync("/api/empresas/me"))).GetProperty("id").GetInt32();
        return (adminEmpresa, empresaId);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r)
    {
        await r.Content.LoadIntoBufferAsync();
        return await r.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static object Estado(string estado, string? motivo = null) => new { estado, motivo };

    // ---------- Acceso ----------

    [Fact]
    public async Task Solo_AdminOMIL_accede_al_panel()
    {
        _app.CrearUsuario("vecina@test.cl", Clave);
        var vecina = await _app.ClienteAutenticadoAsync("vecina@test.cl", Clave);
        var (empresa, _) = await EmpresaRegistradaAsync();

        Assert.Equal(HttpStatusCode.Unauthorized, (await _anonimo.GetAsync("/api/admin/vecinos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await vecina.GetAsync("/api/admin/vecinos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync("/api/admin/empresas")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.PatchAsJsonAsync("/api/admin/vecinos/1/estado", Estado("Aprobada"))).StatusCode);
    }

    // ---------- Vecinos ----------

    [Fact]
    public async Task Lista_vecinos_pendientes_con_sus_comprobantes()
    {
        var id = await VecinoRegistradoConPerfilAsync();
        var admin = await AdminAsync();

        var lista = await Json(await admin.GetAsync("/api/admin/vecinos"));
        var fila = Assert.Single(lista.GetProperty("resultados").EnumerateArray());
        Assert.Equal(id, fila.GetProperty("id").GetInt32());
        Assert.Equal("12345678-5", fila.GetProperty("run").GetString());   // la OMIL sí ve los datos personales
        Assert.Equal(1, fila.GetProperty("cantidadComprobantes").GetInt32());

        var detalle = await Json(await admin.GetAsync($"/api/admin/vecinos/{id}"));
        Assert.True(detalle.GetProperty("tienePerfil").GetBoolean());
        var comprobante = Assert.Single(detalle.GetProperty("comprobantes").EnumerateArray());
        Assert.Equal("boleta-luz.pdf", comprobante.GetProperty("nombreArchivoOriginal").GetString());
    }

    [Fact]
    public async Task Lista_vecinos_puede_incluir_todos_los_estados_de_validacion()
    {
        var pendienteId = await VecinoRegistradoConPerfilAsync();
        var aprobadaId = await VecinoRegistradoConPerfilAsync("aprobada@test.cl", "12.345.679-3");
        var rechazadaId = await VecinoRegistradoConPerfilAsync("rechazada@test.cl", "12.345.680-7");
        var admin = await AdminAsync();
        await admin.PatchAsJsonAsync($"/api/admin/vecinos/{aprobadaId}/estado", Estado("Aprobada"));
        await admin.PatchAsJsonAsync($"/api/admin/vecinos/{rechazadaId}/estado", Estado("Rechazada", MotivoRechazo));

        var lista = await Json(await admin.GetAsync("/api/admin/vecinos?estado=Todos&tamanoPagina=50"));
        var resultados = lista.GetProperty("resultados").EnumerateArray().ToArray();

        Assert.Equal(3, lista.GetProperty("totalResultados").GetInt32());
        Assert.Contains(resultados, v => v.GetProperty("id").GetInt32() == pendienteId);
        Assert.Contains(resultados, v => v.GetProperty("id").GetInt32() == aprobadaId);
        Assert.Contains(resultados, v => v.GetProperty("id").GetInt32() == rechazadaId);
    }

    [Fact]
    public async Task Admin_ve_el_comprobante_original()
    {
        var id = await VecinoRegistradoConPerfilAsync();
        var admin = await AdminAsync();
        var comprobanteId = (await Json(await admin.GetAsync($"/api/admin/vecinos/{id}")))
            .GetProperty("comprobantes")[0].GetProperty("id").GetInt32();

        var archivo = await admin.GetAsync($"/api/admin/comprobantes/{comprobanteId}/archivo");

        Assert.Equal(HttpStatusCode.OK, archivo.StatusCode);
        Assert.Equal("application/pdf", archivo.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", archivo.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Contains("nosniff", archivo.Headers.GetValues("X-Content-Type-Options"));
        Assert.Equal(Archivos.Pdf, await archivo.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Comprobante_inexistente_responde_404()
    {
        var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/admin/comprobantes/9999/archivo")).StatusCode);
    }

    [Fact]
    public async Task Aprobar_vecino_lo_publica_en_la_vitrina_de_inmediato()
    {
        var id = await VecinoRegistradoConPerfilAsync();
        var admin = await AdminAsync();
        var (empresa, empresaId) = await EmpresaRegistradaAsync();
        await admin.PatchAsJsonAsync($"/api/admin/empresas/{empresaId}/estado", Estado("Aprobada"));

        // Pendiente: no aparece en la vitrina
        Assert.Equal(0, (await Json(await empresa.GetAsync("/api/talentos"))).GetProperty("totalResultados").GetInt32());

        var respuesta = await admin.PatchAsJsonAsync($"/api/admin/vecinos/{id}/estado", Estado("Aprobada"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("Aprobada", (await Json(respuesta)).GetProperty("estadoValidacion").GetString());
        var vitrina = await Json(await empresa.GetAsync("/api/talentos"));
        Assert.Equal(1, vitrina.GetProperty("totalResultados").GetInt32());
        Assert.Equal("Analista programador", vitrina.GetProperty("resultados")[0].GetProperty("carreraOcupacion").GetString());
    }

    [Fact]
    public async Task Rechazar_sin_motivo_responde_400()
    {
        var id = await VecinoRegistradoConPerfilAsync();
        var admin = await AdminAsync();

        var sinMotivo = await admin.PatchAsJsonAsync($"/api/admin/vecinos/{id}/estado", Estado("Rechazada"));
        var motivoCorto = await admin.PatchAsJsonAsync($"/api/admin/vecinos/{id}/estado", Estado("Rechazada", "no"));
        var estadoInvalido = await admin.PatchAsJsonAsync($"/api/admin/vecinos/{id}/estado", Estado("Pendiente"));

        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, motivoCorto.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, estadoInvalido.StatusCode);
        _app.EnBd(db => Assert.Equal("Pendiente", db.Usuarios.Single(u => u.Id == id).EstadoValidacion));
    }

    [Fact]
    public async Task Vecino_rechazado_ve_el_motivo_al_iniciar_sesion_y_queda_en_el_historial()
    {
        var id = await VecinoRegistradoConPerfilAsync();
        var admin = await AdminAsync();

        var respuesta = await admin.PatchAsJsonAsync($"/api/admin/vecinos/{id}/estado", Estado("Rechazada", MotivoRechazo));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var login = await _anonimo.PostAsJsonAsync("/api/auth/login", new { email = "maria@test.cl", password = Clave });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Contains(MotivoRechazo, (await Json(login)).GetProperty("detail").GetString());

        var historial = (await Json(await admin.GetAsync($"/api/admin/vecinos/{id}"))).GetProperty("historial");
        var registro = Assert.Single(historial.EnumerateArray());
        Assert.Equal("Rechazada", registro.GetProperty("estadoNuevo").GetString());
        Assert.Equal(MotivoRechazo, registro.GetProperty("motivo").GetString());
        Assert.Equal("Funcionaria OMIL", registro.GetProperty("admin").GetString());
    }

    [Fact]
    public async Task Id_que_no_es_vecino_responde_404()
    {
        var admin = await AdminAsync();
        var adminId = 0;
        _app.EnBd(db => adminId = db.Usuarios.Single(u => u.TipoUsuario == "AdminOMIL").Id);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/admin/vecinos/{adminId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PatchAsJsonAsync("/api/admin/vecinos/9999/estado", Estado("Aprobada"))).StatusCode);
    }

    // ---------- Empresas ----------

    [Fact]
    public async Task Aprobar_empresa_habilita_a_todos_sus_usuarios_para_la_vitrina()
    {
        var (adminEmpresa, empresaId) = await EmpresaRegistradaAsync();
        var reclutador = await _app.ClienteAutenticadoAsync("rrhh@andes.cl", Clave);
        var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.Forbidden, (await reclutador.GetAsync("/api/talentos")).StatusCode);

        var pendientes = await Json(await admin.GetAsync("/api/admin/empresas"));
        Assert.Equal("Andes SpA", pendientes.GetProperty("resultados")[0].GetProperty("razonSocial").GetString());
        Assert.Equal(2, pendientes.GetProperty("resultados")[0].GetProperty("cantidadUsuarios").GetInt32());

        var respuesta = await admin.PatchAsJsonAsync($"/api/admin/empresas/{empresaId}/estado", Estado("Aprobada"));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await reclutador.GetAsync("/api/talentos")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminEmpresa.GetAsync("/api/talentos")).StatusCode);
        _app.EnBd(db => Assert.All(
            db.UsuariosEmpresa.Include(m => m.Usuario).Where(m => m.EmpresaId == empresaId),
            m => Assert.Equal("Aprobada", m.Usuario.EstadoValidacion)));
    }

    [Fact]
    public async Task Rechazar_empresa_bloquea_el_login_de_sus_usuarios_con_motivo()
    {
        var (_, empresaId) = await EmpresaRegistradaAsync();
        var admin = await AdminAsync();

        await admin.PatchAsJsonAsync($"/api/admin/empresas/{empresaId}/estado", Estado("Rechazada", "El RUT no coincide con la razón social informada."));

        var login = await _anonimo.PostAsJsonAsync("/api/auth/login", new { email = "rrhh@andes.cl", password = Clave });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Contains("El RUT no coincide", (await Json(login)).GetProperty("detail").GetString());
        var detalle = await Json(await admin.GetAsync($"/api/admin/empresas/{empresaId}"));
        Assert.Equal("Rechazada", detalle.GetProperty("empresa").GetProperty("estadoValidacion").GetString());
        Assert.Single(detalle.GetProperty("historial").EnumerateArray());
    }

    [Fact]
    public async Task Listado_por_estado_separa_aprobadas_de_pendientes()
    {
        var (_, empresaId) = await EmpresaRegistradaAsync();
        var admin = await AdminAsync();
        await admin.PatchAsJsonAsync($"/api/admin/empresas/{empresaId}/estado", Estado("Aprobada"));

        Assert.Equal(0, (await Json(await admin.GetAsync("/api/admin/empresas"))).GetProperty("totalResultados").GetInt32());
        Assert.Equal(1, (await Json(await admin.GetAsync("/api/admin/empresas?estado=Aprobada"))).GetProperty("totalResultados").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/admin/empresas?estado=Cualquiera")).StatusCode);
    }

    [Fact]
    public async Task Lista_empresas_puede_incluir_todos_los_estados_de_validacion()
    {
        var (_, pendienteId) = await EmpresaRegistradaAsync();
        var (_, aprobadaId) = await EmpresaRegistradaAsync(
            "admin@aprobada.cl", "12.345.679-3", "77.123.456-9", "Empresa Aprobada",
            "rrhh@aprobada.cl", "12.345.680-7");
        var (_, rechazadaId) = await EmpresaRegistradaAsync(
            "admin@rechazada.cl", "12.345.681-5", "78.123.456-7", "Empresa Rechazada",
            "rrhh@rechazada.cl", "12.345.682-3");
        var admin = await AdminAsync();
        await admin.PatchAsJsonAsync($"/api/admin/empresas/{aprobadaId}/estado", Estado("Aprobada"));
        await admin.PatchAsJsonAsync($"/api/admin/empresas/{rechazadaId}/estado", Estado("Rechazada", MotivoRechazo));

        var lista = await Json(await admin.GetAsync("/api/admin/empresas?estado=Todos&tamanoPagina=50"));
        var resultados = lista.GetProperty("resultados").EnumerateArray().ToArray();

        Assert.Equal(3, lista.GetProperty("totalResultados").GetInt32());
        Assert.Contains(resultados, e => e.GetProperty("id").GetInt32() == pendienteId);
        Assert.Contains(resultados, e => e.GetProperty("id").GetInt32() == aprobadaId);
        Assert.Contains(resultados, e => e.GetProperty("id").GetInt32() == rechazadaId);
    }
}
