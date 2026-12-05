using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Api;

public sealed class PrivacidadApiTests : IDisposable
{
    private const string Email = "privacidad@test.cl";
    private const string Clave = "Clave2026!";

    private readonly ApiFactory _app = new();
    private readonly int _usuarioId;
    private readonly int _comunaId;

    public PrivacidadApiTests()
    {
        _comunaId = _app.SembrarComunas();
        var usuarioId = 0;
        _app.EnBd(db =>
        {
            DatosPrueba.CrearVecinoConPerfil(db, Email, "Analista", "Universitaria", 4,
                "SQL", null, null, ley21015: true, nombre: "Titular Prueba", consentimientoInclusion: true);
            usuarioId = db.Usuarios.Single(u => u.Email == Email).Id;
            var perfilId = db.PerfilesLaborales.Single(p => p.UsuarioId == usuarioId).Id;
            db.CursosComplementarios.Add(new CursoComplementario
            {
                PerfilLaboralId = perfilId,
                Nombre = "Curso privado para exportación",
                AnioObtencion = 2024,
            });
            db.SaveChanges();
        });
        _usuarioId = usuarioId;
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Declaracion_publica_identifica_politica_y_textos_provisorios()
    {
        var respuesta = await _app.CreateClient().GetAsync("/api/privacidad/consentimientos");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var politica = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(politica.GetProperty("esProvisional").GetBoolean());
        Assert.Contains("MUESTRA", politica.GetProperty("version").GetString());
        Assert.Contains("example.invalid", politica.GetProperty("urlPolitica").GetString());
        Assert.Contains("NO APROBADA", politica.GetProperty("textoConsentimientoDatos").GetString());
        Assert.Contains("opcional", politica.GetProperty("textoConsentimientoInclusion").GetString());
        Assert.False(politica.GetProperty("retencionAutomaticaHabilitada").GetBoolean());
    }

    [Fact]
    public async Task Revocar_inclusion_registra_decision_y_elimina_el_indicador_guardado()
    {
        using var cliente = await _app.ClienteAutenticadoAsync(Email, Clave);
        var respuesta = await cliente.PutAsJsonAsync(
            "/api/consentimientos/me/inclusion-laboral", new { acepta = false });

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var consentimiento = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(consentimiento.GetProperty("aceptado").GetBoolean());
        Assert.EndsWith("Z", consentimiento.GetProperty("fechaUtc").GetDateTimeOffset().UtcDateTime.ToString("O"));
        var historial = await cliente.GetFromJsonAsync<JsonElement[]>("/api/consentimientos/me/historial");
        Assert.NotNull(historial);
        Assert.Contains(historial, h =>
            h.GetProperty("tipo").GetString() == "InclusionLaboral"
            && h.GetProperty("aceptado").GetBoolean()
            && h.GetProperty("textoConsentimiento").GetString()!.Contains("MUESTRA"));
        Assert.Contains(historial, h =>
            h.GetProperty("tipo").GetString() == "InclusionLaboral"
            && !h.GetProperty("aceptado").GetBoolean());
        _app.EnBd(db =>
        {
            var perfil = db.PerfilesLaborales.Single(p => p.UsuarioId == _usuarioId);
            Assert.Null(perfil.DiscapacidadLey21015);
            Assert.Contains(db.Consentimientos, c =>
                c.UsuarioId == _usuarioId && c.Tipo == TiposConsentimiento.InclusionLaboral && !c.Aceptado);
            Assert.Contains(db.AuditoriaAccesoDatos, a =>
                a.ActorUsuarioId == _usuarioId && a.Accion == "ConsentimientoRevocado");
        });
    }

    [Fact]
    public async Task Titular_exporta_sus_datos_y_la_operacion_queda_auditada()
    {
        using var cliente = await _app.ClienteAutenticadoAsync(Email, Clave);

        var respuesta = await cliente.GetAsync("/api/usuarios/me/exportacion");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var exportacion = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Titular Prueba", exportacion.GetProperty("datosPersonales")
            .GetProperty("nombreCompleto").GetString());
        Assert.NotEmpty(exportacion.GetProperty("consentimientos").EnumerateArray());
        Assert.Equal("Curso privado para exportación",
            exportacion.GetProperty("cursosComplementarios")[0].GetProperty("nombre").GetString());
        _app.EnBd(db => Assert.Contains(db.AuditoriaAccesoDatos, a =>
            a.ActorUsuarioId == _usuarioId && a.Accion == "Exportacion"));
    }

    [Fact]
    public async Task Titular_rectifica_sus_datos_con_su_sesion_autenticada()
    {
        using var cliente = await _app.ClienteAutenticadoAsync(Email, Clave);
        var respuesta = await cliente.PutAsJsonAsync("/api/usuarios/me", new
        {
            run = "12.345.678-5",
            nombreCompleto = "Titular Rectificado",
            email = "titular-rectificado@test.cl",
            telefono = "+56912345678",
            direccion = "Nueva direccion",
            comunaId = _comunaId,
        });

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var datos = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Titular Rectificado", datos.GetProperty("nombreCompleto").GetString());
        _app.EnBd(db =>
        {
            Assert.Equal("titular-rectificado@test.cl", db.Usuarios.Single(u => u.Id == _usuarioId).Email);
            Assert.Contains(db.AuditoriaAccesoDatos, a =>
                a.ActorUsuarioId == _usuarioId && a.Accion == "Rectificacion");
        });
    }

    [Fact]
    public async Task Rectificar_datos_personales_sigue_requiriendo_autenticacion()
    {
        var cliente = _app.CreateClient();
        var respuesta = await cliente.PutAsJsonAsync("/api/usuarios/me", new
        {
            run = "12.345.678-5",
            nombreCompleto = "Titular Rectificado",
            email = "titular-rectificado@test.cl",
            telefono = "+56912345678",
            direccion = "Nueva direccion",
            comunaId = _comunaId,
        });

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Solicitar_anonimizacion_bloquea_cuenta_y_registra_la_solicitud()
    {
        using var cliente = await _app.ClienteAutenticadoAsync(Email, Clave);

        var respuesta = await cliente.PostAsync("/api/usuarios/me/anonimizacion", content: null);

        Assert.Equal(HttpStatusCode.Accepted, respuesta.StatusCode);
        _app.EnBd(db =>
        {
            Assert.False(db.Usuarios.Single(u => u.Id == _usuarioId).Activo);
            Assert.Contains(db.SolicitudesAnonimizacion, s =>
                s.UsuarioId == _usuarioId && s.Estado == EstadosSolicitudAnonimizacion.Pendiente);
            Assert.Contains(db.Consentimientos, c =>
                c.UsuarioId == _usuarioId && c.Tipo == TiposConsentimiento.DatosPersonales && !c.Aceptado);
            Assert.Contains(db.AuditoriaAccesoDatos, a =>
                a.ActorUsuarioId == _usuarioId && a.Accion == "SolicitudAnonimizacion");
        });
    }

    [Fact]
    public async Task OMIL_completa_solicitud_y_anonimiza_los_identificadores()
    {
        using var titular = await _app.ClienteAutenticadoAsync(Email, Clave);
        var solicitudResp = await titular.PostAsync("/api/usuarios/me/anonimizacion", content: null);
        Assert.Equal(HttpStatusCode.Accepted, solicitudResp.StatusCode);
        var solicitud = await solicitudResp.Content.ReadFromJsonAsync<JsonElement>();
        var solicitudId = solicitud.GetProperty("id").GetInt32();

        _app.EnBd(db => DatosPrueba.CrearUsuario(
                db, "admin-privacidad@test.cl", Clave, tipo: "AdminOMIL", estado: "Aprobada"));
        using var admin = await _app.ClienteAutenticadoAsync("admin-privacidad@test.cl", Clave);
        var motivoInvalido = await admin.PatchAsJsonAsync($"/api/admin/anonimizaciones/{solicitudId}", new
        {
                completar = true,
                motivo = "corto",
        });
        Assert.Equal(HttpStatusCode.BadRequest, motivoInvalido.StatusCode);

        var respuesta = await admin.PatchAsJsonAsync($"/api/admin/anonimizaciones/{solicitudId}", new
        {
                completar = true,
                motivo = "Solicitud verificada y sin procesos activos.",
        });

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        _app.EnBd(db =>
        {
                var usuario = db.Usuarios.Single(u => u.Id == _usuarioId);
                Assert.StartsWith("ANON-RUN-", usuario.Run);
                Assert.Null(usuario.PasswordHash);
                Assert.False(usuario.Activo);
                var perfil = db.PerfilesLaborales.Single(p => p.UsuarioId == _usuarioId);
                Assert.Null(perfil.DiscapacidadLey21015);
                Assert.Empty(db.AntecedentesEducacionales.Where(a => a.PerfilLaboralId == perfil.Id));
                Assert.Empty(db.ExperienciasLaborales.Where(e => e.PerfilLaboralId == perfil.Id));
                Assert.Contains(db.SolicitudesAnonimizacion, s =>
                    s.Id == solicitudId && s.Estado == EstadosSolicitudAnonimizacion.Completada);
        });
    }
}
