using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Models;
using ProviEmplea.Services;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// PATCH /api/omil/intermediaciones/{id}/estado hasta Colocado (PB_16 sobre la intermediación
/// OMIL): el talento sale de la vitrina, sus otras solicitudes activas se cierran con motivo y
/// quedan en la bitácora, y el vecino vuelve a publicarse con /perfil/disponibilidad.
/// </summary>
public sealed class EtapasSolicitudesApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string EmailVecino = "talento@etapas.invalid";
    private const string EmailAdmin = "admin@omil.etapas.invalid";
    private const string Empresa1 = "empresa1@etapas.invalid";
    private const string Empresa2 = "empresa2@etapas.invalid";
    private const string RutaCrear = "/api/empresas/me/solicitudes-talento";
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
            DatosPrueba.AutorizarContacto(db, EmailVecino);
            DatosPrueba.CrearEmpresa(db, rubro, Empresa1, "ET-EMP-1", aprobada: true);
            DatosPrueba.CrearEmpresa(db, rubro, Empresa2, "ET-EMP-2", aprobada: true);
            DatosPrueba.CrearUsuario(db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada");
        });
        _codigoTalento = codigo;
    }

    public void Dispose() => _app.Dispose();

    // Entrada: dos empresas con solicitud activa por el mismo talento. Acción: la OMIL lleva una
    // a Colocado. Resultado: el talento sale de la vitrina y la otra solicitud se cierra con motivo.
    [Fact]
    public async Task Colocar_saca_de_la_vitrina_y_cierra_las_demas_solicitudes()
    {
        using var admin = await AdminAsync();
        var colocada = await SolicitudAsync(Empresa1);
        var otra = await SolicitudAsync(Empresa2);
        await CambiarEstadoAsync(admin, colocada, "EnGestion");
        await CambiarEstadoAsync(admin, colocada, "DerivadoEmpresa");

        var respuesta = await CambiarEstadoAsync(admin, colocada, "Colocado");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.False((await Json(respuesta)).GetProperty("procesoActivo").GetBoolean());
        Assert.False(await EnVitrinaAsync());
        _app.EnBd(db =>
        {
            var cerrada = db.SolicitudesTalento.Single(s => s.Id == otra);
            Assert.Equal(EstadosSolicitudTalento.CerradoSinColocacion, cerrada.Estado);
            Assert.Equal(IntermediacionService.MotivoCierrePorColocacion, cerrada.MotivoCierre);
            Assert.False(cerrada.ProcesoActivo);
            Assert.Contains(db.BitacoraIntermediacion, b => b.IdSolicitud == otra
                && b.TipoAccion == TiposAccionIntermediacion.Cierre
                && b.EstadoNuevo == EstadosSolicitudTalento.CerradoSinColocacion);
            Assert.NotNull(db.PerfilesLaborales.Single(p => p.Id == cerrada.PerfilLaboralId).FechaContratacionUtc);
        });
    }

    // Entrada: solicitud colocada (el talento ya no está en la vitrina). Acción: la OMIL abre el
    // detalle. Resultado: 200 con la bitácora, sin CV ciego y con el acceso auditado.
    [Fact]
    public async Task Omil_ve_el_detalle_de_un_caso_colocado_sin_cv_ciego()
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAsync(Empresa1);
        await CambiarEstadoAsync(admin, id, "EnGestion");
        await CambiarEstadoAsync(admin, id, "DerivadoEmpresa");
        await CambiarEstadoAsync(admin, id, "Colocado");

        var respuesta = await admin.GetAsync($"/api/omil/intermediaciones/{id}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var detalle = await Json(respuesta);
        Assert.Equal("Colocado", detalle.GetProperty("estado").GetString());
        Assert.Equal(JsonValueKind.Null, detalle.GetProperty("cvCiego").ValueKind);
        Assert.Equal(5, detalle.GetProperty("bitacora").GetArrayLength());   // incluye la entrega del contacto al derivar
        // Aunque no haya CV, la OMIL vio datos personales del vecino: el acceso queda auditado.
        _app.EnBd(db => Assert.Contains(db.AuditoriaAccesosPii, a => a.IdSolicitud == id));
    }

    // Entrada: talento colocado. Acción: el vecino se declara disponible. Resultado: vuelve a la vitrina.
    [Fact]
    public async Task Vecino_colocado_vuelve_a_la_vitrina_al_declararse_disponible()
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAsync(Empresa1);
        await CambiarEstadoAsync(admin, id, "EnGestion");
        await CambiarEstadoAsync(admin, id, "DerivadoEmpresa");
        await CambiarEstadoAsync(admin, id, "Colocado");
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);

        var respuesta = await vecino.PatchAsJsonAsync("/api/vecinos/me/perfil/disponibilidad", new { disponible = true });

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(await EnVitrinaAsync());
    }

    // Entrada: solicitud en EnGestion. Acción: saltar a Colocado. Resultado: 409 y el talento sigue publicado.
    [Fact]
    public async Task No_se_puede_colocar_sin_pasar_por_derivado_empresa()
    {
        using var admin = await AdminAsync();
        var id = await SolicitudAsync(Empresa1);
        await CambiarEstadoAsync(admin, id, "EnGestion");

        var respuesta = await CambiarEstadoAsync(admin, id, "Colocado");

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.True(await EnVitrinaAsync());
    }

    private Task<HttpClient> AdminAsync() => _app.ClienteAutenticadoAsync(EmailAdmin, Clave);

    private async Task<int> SolicitudAsync(string emailEmpresa)
    {
        using var empresa = await _app.ClienteAutenticadoAsync(emailEmpresa, Clave);
        var respuesta = await empresa.PostAsJsonAsync(RutaCrear, new { codigosTalento = new[] { _codigoTalento } });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await Json(respuesta))[0].GetProperty("id").GetInt32();
    }

    private static async Task<HttpResponseMessage> CambiarEstadoAsync(HttpClient admin, int id, string estado)
    {
        var respuesta = await admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{id}/estado",
            new { estado, observacion = $"Cambio a {estado} registrado en la prueba." });
        if (estado != "Colocado")
            Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return respuesta;
    }

    private async Task<bool> EnVitrinaAsync()
    {
        using var empresa = await _app.ClienteAutenticadoAsync(Empresa1, Clave);
        var pagina = await Json(await empresa.GetAsync("/api/talentos"));
        return pagina.GetProperty("resultados").EnumerateArray()
            .Any(t => t.GetProperty("codigoTalento").GetString() == _codigoTalento);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) =>
        await r.Content.ReadFromJsonAsync<JsonElement>();
}
