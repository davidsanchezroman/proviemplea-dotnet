using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// PATCH /api/admin/solicitudes-talento/{id}/etapa (PB_16, RF_08): la OMIL registra la etapa
/// del proceso. Al contratar, el talento sale de la vitrina y se cierran sus otras solicitudes.
/// </summary>
public sealed class EtapasSolicitudesApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string EmailVecino = "talento@etapas.invalid";
    private const string EmailAdmin = "admin@omil.etapas.invalid";
    private const string Empresa1 = "empresa1@etapas.invalid";
    private const string Empresa2 = "empresa2@etapas.invalid";
    private const string RutaCrear = "/api/empresas/me/solicitudes-talento";
    private const string Motivo = "La empresa eligió a otra persona.";
    private readonly ApiFactory _app = new();
    private readonly string _codigoTalento;

    public EtapasSolicitudesApiTests()
    {
        _app.SembrarComunas();
        var rubro = _app.SembrarRubros();
        string codigo = "";
        _app.EnBd(db =>
        {
            codigo = DatosPrueba.CrearVecinoConPerfil(
                db, EmailVecino, "Analista", "Universitaria", 4, "C#, SQL", "Inglés", 900_000);
            DatosPrueba.CrearEmpresa(db, rubro, Empresa1, "ET-EMP-1", aprobada: true);
            DatosPrueba.CrearEmpresa(db, rubro, Empresa2, "ET-EMP-2", aprobada: true);
            DatosPrueba.CrearUsuario(db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada");
        });
        _codigoTalento = codigo;
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Admin_mueve_autorizada_a_entrevista_y_registra_historial()
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);

        var respuesta = await CambiarEtapaAsync(admin, id, "Entrevista");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.Equal("Entrevista", cuerpo.GetProperty("estado").GetString());
        Assert.True(cuerpo.GetProperty("procesoActivo").GetBoolean());
        Assert.Equal(_codigoTalento, cuerpo.GetProperty("codigoTalento").GetString());
        _app.EnBd(db =>
        {
            var historial = db.HistorialEtapasSolicitud.Where(h => h.SolicitudTalentoId == id)
                .OrderBy(h => h.Id).Select(h => h.EstadoNuevo).ToList();
            Assert.Equal(["Pendiente OMIL", "Autorizada", "Entrevista"], historial);
            Assert.All(db.HistorialEtapasSolicitud, h => Assert.NotNull(h.ActorUsuarioId));
        });
    }

    [Theory]
    [InlineData(false, "Entrevista", null, true)]
    [InlineData(false, "Contratado", null, false)]
    [InlineData(false, "No seleccionado", Motivo, false)]
    [InlineData(false, "Cerrada", Motivo, false)]
    [InlineData(true, "Contratado", null, false)]
    [InlineData(true, "No seleccionado", Motivo, false)]
    [InlineData(true, "Cerrada", Motivo, false)]
    public async Task Transiciones_permitidas_desde_autorizada_y_entrevista(
        bool desdeEntrevista, string estado, string? motivo, bool sigueActivo)
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);
        if (desdeEntrevista)
            Assert.Equal(HttpStatusCode.OK, (await CambiarEtapaAsync(admin, id, "Entrevista")).StatusCode);

        var respuesta = await CambiarEtapaAsync(admin, id, estado, motivo);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        _app.EnBd(db =>
        {
            var solicitud = db.SolicitudesTalento.Single();
            Assert.Equal(estado, solicitud.Estado);
            Assert.Equal(sigueActivo, solicitud.ProcesoActivo);
            var ultima = db.HistorialEtapasSolicitud.OrderBy(h => h.Id).Last();
            Assert.Equal(desdeEntrevista ? "Entrevista" : "Autorizada", ultima.EstadoAnterior);
            Assert.Equal(estado, ultima.EstadoNuevo);
            Assert.Equal(motivo, ultima.Motivo);
        });
    }

    [Fact]
    public async Task Motivo_de_exactamente_diez_caracteres_se_acepta()
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);

        var respuesta = await CambiarEtapaAsync(admin, id, "Cerrada", "  1234567890  ");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        _app.EnBd(db => Assert.Equal("1234567890",
            db.HistorialEtapasSolicitud.Single(h => h.EstadoNuevo == "Cerrada").Motivo));
    }

    [Fact]
    public async Task Entrevista_desde_pendiente_es_conflicto()
    {
        using var admin = await AdminAsync();
        var id = await CrearSolicitudAsync(Empresa1);

        var respuesta = await CambiarEtapaAsync(admin, id, "Entrevista");

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        _app.EnBd(db => Assert.Equal("Pendiente OMIL", db.SolicitudesTalento.Single().Estado));
    }

    [Fact]
    public async Task Contratar_desde_pendiente_es_conflicto_y_el_talento_sigue_en_la_vitrina()
    {
        using var admin = await AdminAsync();
        var id = await CrearSolicitudAsync(Empresa1);

        var respuesta = await CambiarEtapaAsync(admin, id, "Contratado");

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        _app.EnBd(db => Assert.Null(db.PerfilesLaborales.Single().FechaContratacionUtc));
        Assert.Contains(_codigoTalento, await CodigosEnVitrinaAsync());
    }

    [Fact]
    public async Task Pendiente_se_puede_cerrar_con_motivo()
    {
        using var admin = await AdminAsync();
        var id = await CrearSolicitudAsync(Empresa1);

        var respuesta = await CambiarEtapaAsync(admin, id, "Cerrada", "La empresa retiró la solicitud.");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.False((await Json(respuesta)).GetProperty("procesoActivo").GetBoolean());
        _app.EnBd(db => Assert.Equal("La empresa retiró la solicitud.",
            db.HistorialEtapasSolicitud.Single(h => h.EstadoNuevo == "Cerrada").Motivo));
    }

    [Fact]
    public async Task Estado_final_no_admite_nuevas_transiciones()
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEtapaAsync(admin, id, "No seleccionado", Motivo)).StatusCode);

        var respuesta = await CambiarEtapaAsync(admin, id, "Entrevista");

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        _app.EnBd(db =>
        {
            var solicitud = db.SolicitudesTalento.Single();
            Assert.Equal("No seleccionado", solicitud.Estado);
            Assert.False(solicitud.ProcesoActivo);
        });
    }

    [Theory]
    [InlineData("Cerrada", null)]
    [InlineData("Cerrada", "corto")]
    [InlineData("No seleccionado", "          ")]
    public async Task Cerrar_o_no_seleccionar_sin_motivo_es_invalido(string estado, string? motivo)
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);

        var respuesta = await CambiarEtapaAsync(admin, id, estado, motivo);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.True((await Json(respuesta)).GetProperty("errors").TryGetProperty("Motivo", out _));
        _app.EnBd(db => Assert.Equal("Autorizada", db.SolicitudesTalento.Single().Estado));
    }

    [Theory]
    [InlineData("Aprobada")]
    [InlineData("Autorizada")]
    [InlineData("Pendiente OMIL")]
    [InlineData("")]
    public async Task Estado_fuera_de_dominio_es_invalido(string estado)
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);

        var respuesta = await CambiarEtapaAsync(admin, id, estado);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Contratar_saca_al_talento_de_la_vitrina_y_cierra_solicitudes_de_otras_empresas()
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);
        var otra = await SolicitudAutorizadaAsync(Empresa2, admin);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEtapaAsync(admin, otra, "Entrevista")).StatusCode);
        var (otroPerfil, otraDeOtroPerfil) = CrearSolicitudDeOtroPerfil();
        var antes = DateTimeOffset.UtcNow;
        Assert.Contains(_codigoTalento, await CodigosEnVitrinaAsync());

        var respuesta = await CambiarEtapaAsync(admin, id, "Contratado");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await Json(respuesta);
        Assert.Equal("Contratado", cuerpo.GetProperty("estado").GetString());
        Assert.False(cuerpo.GetProperty("procesoActivo").GetBoolean());
        Assert.Equal(1, cuerpo.GetProperty("solicitudesCerradasPorContratacion").GetInt32());
        Assert.DoesNotContain(_codigoTalento, await CodigosEnVitrinaAsync());
        _app.EnBd(db =>
        {
            var contratado = db.SolicitudesTalento.Single(s => s.Id == id);
            Assert.True(db.PerfilesLaborales.Single(p => p.Id == contratado.PerfilLaboralId).FechaContratacionUtc >= antes);
            Assert.Contains(db.HistorialEtapasSolicitud, h => h.SolicitudTalentoId == id
                && h.EstadoAnterior == "Autorizada" && h.EstadoNuevo == "Contratado");
            var cerrada = db.SolicitudesTalento.Single(s => s.Id == otra);
            Assert.Equal(EstadosSolicitudTalento.Cerrada, cerrada.Estado);
            Assert.False(cerrada.ProcesoActivo);
            var fila = db.HistorialEtapasSolicitud.Single(h => h.SolicitudTalentoId == otra && h.EstadoNuevo == "Cerrada");
            Assert.Equal("Entrevista", fila.EstadoAnterior);
            Assert.False(string.IsNullOrWhiteSpace(fila.Motivo));
            // Otros talentos no se ven afectados.
            Assert.Null(db.PerfilesLaborales.Single(p => p.Id == otroPerfil).FechaContratacionUtc);
            var ajena = db.SolicitudesTalento.Single(s => s.Id == otraDeOtroPerfil);
            Assert.True(ajena.ProcesoActivo);
            Assert.Equal("Pendiente OMIL", ajena.Estado);
        });
    }

    [Fact]
    public async Task Vecino_contratado_vuelve_a_la_vitrina_sin_reabrir_sus_solicitudes()
    {
        using var admin = await AdminAsync();
        var contratada = await SolicitudAutorizadaAsync(Empresa1, admin);
        var cerradaPorContratacion = await SolicitudAutorizadaAsync(Empresa2, admin);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEtapaAsync(admin, contratada, "Contratado")).StatusCode);
        Assert.DoesNotContain(_codigoTalento, await CodigosEnVitrinaAsync());

        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);
        var respuesta = await vecino.PatchAsJsonAsync("/api/vecinos/me/perfil/disponibilidad", new { disponible = true });

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Contains(_codigoTalento, await CodigosEnVitrinaAsync());
        _app.EnBd(db =>
        {
            Assert.Equal("Contratado", db.SolicitudesTalento.Single(s => s.Id == contratada).Estado);
            var cerrada = db.SolicitudesTalento.Single(s => s.Id == cerradaPorContratacion);
            Assert.Equal("Cerrada", cerrada.Estado);
            Assert.False(cerrada.ProcesoActivo);
        });
        // Una empresa puede volver a solicitarlo y la OMIL autorizarlo.
        var nueva = await SolicitudAutorizadaAsync(Empresa2, admin);
        _app.EnBd(db => Assert.Equal("Autorizada", db.SolicitudesTalento.Single(s => s.Id == nueva).Estado));
    }

    [Fact]
    public async Task Contratar_no_reabre_ni_modifica_solicitudes_ya_cerradas()
    {
        using var admin = await AdminAsync();
        var cerrada = await CrearSolicitudAsync(Empresa2);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEtapaAsync(admin, cerrada, "Cerrada", Motivo)).StatusCode);
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);

        var respuesta = await CambiarEtapaAsync(admin, id, "Contratado");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(0, (await Json(respuesta)).GetProperty("solicitudesCerradasPorContratacion").GetInt32());
        _app.EnBd(db => Assert.Equal(2, db.HistorialEtapasSolicitud.Count(h => h.SolicitudTalentoId == cerrada)));
    }

    [Fact]
    public async Task Talento_contratado_no_puede_solicitarse_nuevamente()
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEtapaAsync(admin, id, "Contratado")).StatusCode);
        using var empresa2 = await _app.ClienteAutenticadoAsync(Empresa2, Clave);

        var respuesta = await empresa2.PostAsJsonAsync(RutaCrear, new { codigosTalento = new[] { _codigoTalento } });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        _app.EnBd(db => Assert.Single(db.SolicitudesTalento));
    }

    [Fact]
    public async Task No_se_autoriza_solicitud_de_un_perfil_ya_contratado()
    {
        using var admin = await AdminAsync();
        var id = await CrearSolicitudAsync(Empresa1);
        _app.EnBd(db =>
        {
            db.PerfilesLaborales.Single().FechaContratacionUtc = DateTimeOffset.UtcNow;
            db.SaveChanges();
        });

        var respuesta = await admin.PatchAsync($"/api/admin/solicitudes-talento/{id}/autorizar", content: null);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        _app.EnBd(db => Assert.Equal("Pendiente OMIL", db.SolicitudesTalento.Single().Estado));
    }

    /// <summary>
    /// Entrada: solicitud autorizada que la OMIL pasa a "Entrevista".
    /// Acción: la empresa pide el CV ciego. Resultado: 403; desde la entrevista intermedia la OMIL.
    /// </summary>
    [Fact]
    public async Task Empresa_no_ve_el_cv_ciego_durante_la_entrevista()
    {
        using var admin = await AdminAsync();
        using var empresa = await _app.ClienteAutenticadoAsync(Empresa1, Clave);
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);
        Assert.Equal(HttpStatusCode.OK, (await empresa.GetAsync($"{RutaCrear}/{id}/cv-ciego")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEtapaAsync(admin, id, "Entrevista")).StatusCode);

        var cv = await empresa.GetAsync($"{RutaCrear}/{id}/cv-ciego");

        Assert.Equal(HttpStatusCode.Forbidden, cv.StatusCode);
        Assert.Contains("etapa actual", await cv.Content.ReadAsStringAsync());
    }

    /// <summary>
    /// Entrada: solicitud autorizada que termina (contratación, no seleccionado o cierre).
    /// Acción: la empresa pide el CV ciego. Resultado: 403 indicando que el proceso finalizó.
    /// </summary>
    [Theory]
    [InlineData("Contratado", null)]
    [InlineData("No seleccionado", Motivo)]
    [InlineData("Cerrada", Motivo)]
    public async Task Empresa_no_ve_el_cv_ciego_tras_cerrar_el_proceso(string estado, string? motivo)
    {
        using var admin = await AdminAsync();
        using var empresa = await _app.ClienteAutenticadoAsync(Empresa1, Clave);
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);
        Assert.Equal(HttpStatusCode.OK, (await CambiarEtapaAsync(admin, id, estado, motivo)).StatusCode);

        var cv = await empresa.GetAsync($"{RutaCrear}/{id}/cv-ciego");

        Assert.Equal(HttpStatusCode.Forbidden, cv.StatusCode);
        Assert.Contains("finalizó", await cv.Content.ReadAsStringAsync());
    }

    /// <summary>La ruta de contacto directo ya no existe: la empresa nunca recibe la PII del vecino.</summary>
    [Fact]
    public async Task Ruta_de_contacto_directo_no_existe()
    {
        using var admin = await AdminAsync();
        using var empresa = await _app.ClienteAutenticadoAsync(Empresa1, Clave);
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);

        var contacto = await empresa.GetAsync($"{RutaCrear}/{id}/contacto");

        Assert.Equal(HttpStatusCode.NotFound, contacto.StatusCode);
    }

    [Fact]
    public async Task Empresa_y_vecino_no_pueden_mover_etapas()
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAutorizadaAsync(Empresa1, admin);
        using var empresa = await _app.ClienteAutenticadoAsync(Empresa1, Clave);
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);

        Assert.Equal(HttpStatusCode.Forbidden, (await CambiarEtapaAsync(empresa, id, "Entrevista")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await CambiarEtapaAsync(vecino, id, "Entrevista")).StatusCode);
        _app.EnBd(db => Assert.Equal("Autorizada", db.SolicitudesTalento.Single().Estado));
    }

    [Fact]
    public async Task Sin_token_no_puede_mover_etapas()
    {
        using var anonimo = _app.CreateClient();

        var respuesta = await CambiarEtapaAsync(anonimo, 1, "Entrevista");

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Solicitud_inexistente_da_404()
    {
        using var admin = await AdminAsync();

        var respuesta = await CambiarEtapaAsync(admin, 999, "Entrevista");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    private Task<HttpClient> AdminAsync() => _app.ClienteAutenticadoAsync(EmailAdmin, Clave);

    /// <summary>Otro vecino con una solicitud pendiente de la empresa 2 (para verificar aislamiento).</summary>
    private (int PerfilId, int SolicitudId) CrearSolicitudDeOtroPerfil()
    {
        (int, int) ids = default;
        _app.EnBd(db =>
        {
            var codigo = DatosPrueba.CrearVecinoConPerfil(
                db, "otro@etapas.invalid", "Contador", "Universitaria", 2, null, null, null);
            CodigoTalento.TryParse(codigo, out var perfilId);
            var empresaId = db.UsuariosEmpresa.Single(m => m.Usuario.Email == Empresa2).EmpresaId;
            var solicitud = new SolicitudTalento { EmpresaId = empresaId, PerfilLaboralId = perfilId };
            db.SolicitudesTalento.Add(solicitud);
            db.SaveChanges();
            ids = (perfilId, solicitud.Id);
        });
        return ids;
    }

    private async Task<int> CrearSolicitudAsync(string emailEmpresa)
    {
        using var empresa = await _app.ClienteAutenticadoAsync(emailEmpresa, Clave);
        var respuesta = await empresa.PostAsJsonAsync(RutaCrear, new { codigosTalento = new[] { _codigoTalento } });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await Json(respuesta))[0].GetProperty("id").GetInt32();
    }

    private async Task<int> SolicitudAutorizadaAsync(string emailEmpresa, HttpClient admin)
    {
        var id = await CrearSolicitudAsync(emailEmpresa);
        var autorizacion = await admin.PatchAsync($"/api/admin/solicitudes-talento/{id}/autorizar", content: null);
        Assert.Equal(HttpStatusCode.OK, autorizacion.StatusCode);
        return id;
    }

    private static Task<HttpResponseMessage> CambiarEtapaAsync(
        HttpClient cliente, int id, string estado, string? motivo = null) =>
        cliente.PatchAsJsonAsync($"/api/admin/solicitudes-talento/{id}/etapa", new { estado, motivo });

    private async Task<string[]> CodigosEnVitrinaAsync()
    {
        using var empresa = await _app.ClienteAutenticadoAsync(Empresa1, Clave);
        var pagina = await Json(await empresa.GetAsync("/api/talentos"));
        return pagina.GetProperty("resultados").EnumerateArray()
            .Select(t => t.GetProperty("codigoTalento").GetString()!).ToArray();
    }

    private static async Task<JsonElement> Json(HttpResponseMessage respuesta) =>
        await respuesta.Content.ReadFromJsonAsync<JsonElement>();
}
