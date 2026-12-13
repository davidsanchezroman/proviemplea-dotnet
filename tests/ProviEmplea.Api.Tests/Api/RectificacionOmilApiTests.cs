using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Models;
using ProviEmplea.Services;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// PUT /api/admin/vecinos/{id} y PUT /api/admin/empresas/{id} (T-06): la OMIL corrige datos a pedido
/// del titular. Entrada: vecino aprobado y empresa aprobada. Acción: la OMIL envía la corrección
/// (incluso con campos fuera de la lista blanca). Resultado: solo cambian los campos permitidos,
/// cambiar la comuna devuelve al vecino a Pendiente y cada corrección queda auditada.
/// </summary>
public sealed class RectificacionOmilApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string EmailAdmin = "admin@omil.rectificacion.invalid";
    private const string EmailVecino = "vecino@rectificacion.invalid";
    private const string EmailEmpresa = "empresa@rectificacion.invalid";
    private readonly ApiFactory _app = new();
    private readonly int _providencia;
    private readonly int _rubro;
    private int _vecinoId;
    private int _empresaId;
    private string _run = "";

    public RectificacionOmilApiTests()
    {
        _providencia = _app.SembrarComunas();
        _rubro = _app.SembrarRubros();
        _app.EnBd(db =>
        {
            DatosPrueba.CrearUsuario(db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada");
            DatosPrueba.CrearVecinoConPerfil(db, EmailVecino, "Analista", "Universitaria", 2, null, null, null);
            var vecino = db.Usuarios.Single(u => u.Email == EmailVecino);
            _vecinoId = vecino.Id;
            _run = vecino.Run;
            _empresaId = DatosPrueba.CrearEmpresa(db, _rubro, EmailEmpresa, "RE-EMP-1", aprobada: true);
        });
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Corrige_contacto_del_vecino_sin_tocar_run_correo_ni_estado()
    {
        using var admin = await AdminAsync();
        var r = await admin.PutAsJsonAsync($"/api/admin/vecinos/{_vecinoId}", new
        {
            nombreCompleto = "  Vecino Corregido  ",
            telefono = "+56 9 1111 2222",
            direccion = "Av. Providencia 1234",
            comunaId = _providencia,
            estadoValidacion = "Rechazada",       // fuera de la lista blanca: se ignora
        });

        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        _app.EnBd(db =>
        {
            var u = db.Usuarios.Single(x => x.Id == _vecinoId);
            Assert.Equal(("Vecino Corregido", "+56 9 1111 2222", "Av. Providencia 1234"), (u.NombreCompleto, u.Telefono, u.Direccion));
            Assert.Equal((_run, EmailVecino, "Aprobada"), (u.Run, u.Email, u.EstadoValidacion));
            var a = db.AuditoriaAccesoDatos.Single(x => x.Accion == "Rectificacion");
            Assert.Equal(("AdminOMIL", "DatosPersonales", _vecinoId.ToString(), "RectificacionOMIL"), (a.ActorRol, a.Recurso, a.RecursoId, a.Finalidad));
        });
    }

    // Entrada: RUN y correo nuevos. Acción: la OMIL los envía sin motivo, repetidos y con motivo.
    // Resultado: 400, 409 y luego el cambio con su motivo en el historial, sin los valores ni cambio de estado.
    [Fact]
    public async Task Cambiar_run_o_correo_exige_motivo_y_queda_en_el_historial()
    {
        using var admin = await AdminAsync();
        var ruta = $"/api/admin/vecinos/{_vecinoId}";
        object Cuerpo(string run, string email, string? motivo) =>
            new { run, email, motivo, nombreCompleto = "Vecino Prueba", comunaId = _providencia };
        const string motivo = "Error de digitación en el registro.";

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(ruta, Cuerpo("12.345.678-5", "nuevo@rectificacion.invalid", null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(ruta, Cuerpo("12.345.678-0", EmailVecino, motivo))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(ruta, Cuerpo("12.345.678-5", EmailEmpresa, motivo))).StatusCode);
        _app.EnBd(db => Assert.Equal((_run, EmailVecino), (db.Usuarios.Single(u => u.Id == _vecinoId).Run, db.Usuarios.Single(u => u.Id == _vecinoId).Email)));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(ruta, Cuerpo("12.345.678-5", "Nuevo@Rectificacion.invalid", motivo))).StatusCode);
        // Reenviar los mismos valores no es un cambio: no pide motivo ni agrega historial.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync(ruta, Cuerpo("12345678-5", "nuevo@rectificacion.invalid", null))).StatusCode);

        _app.EnBd(db =>
        {
            var u = db.Usuarios.Single(x => x.Id == _vecinoId);
            Assert.Equal(("12345678-5", "nuevo@rectificacion.invalid", "Aprobada"), (u.Run, u.Email, u.EstadoValidacion));
            var h = db.ValidacionesCuenta.Single(v => v.CuentaId == _vecinoId);
            Assert.Equal(("Aprobada", $"Corrección de la OMIL: RUN y correo. {motivo}"), (h.EstadoNuevo, h.Motivo));
            Assert.Single(db.AuditoriaAccesoDatos.Where(x => x.Recurso == "IdentidadVecino" && x.ActorRol == "AdminOMIL"));
        });
        // El ingreso ahora usa el correo nuevo.
        using var vecino = await _app.ClienteAutenticadoAsync("nuevo@rectificacion.invalid", Clave);
    }

    [Fact]
    public async Task Cambiar_la_comuna_de_un_vecino_aprobado_lo_devuelve_a_pendiente()
    {
        var otra = 0;
        _app.EnBd(db => otra = db.Comunas.First(c => !c.EsProvidencia).Id);
        using var admin = await AdminAsync();

        var r = await admin.PutAsJsonAsync($"/api/admin/vecinos/{_vecinoId}", Vecino(otra));

        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        _app.EnBd(db =>
        {
            Assert.Equal("Pendiente", db.Usuarios.Single(x => x.Id == _vecinoId).EstadoValidacion);
            Assert.Equal(0, db.Vitrina.Count());   // sale de la vitrina hasta revalidar la residencia
            Assert.Single(db.AuditoriaAccesoDatos.Where(x => x.Accion == "CambioEstado" && x.RecursoId == _vecinoId.ToString()));
            // La ficha de la OMIL muestra por qué volvió a Pendiente (historial de validación, V25).
            var historial = db.ValidacionesCuenta.Single(v => v.CuentaId == _vecinoId);
            Assert.Equal(("Pendiente", DatosTitularService.MotivoComunaRectificada), (historial.EstadoNuevo, historial.Motivo));
        });
    }

    [Fact]
    public async Task Cambiar_la_comuna_de_un_vecino_pendiente_no_cambia_su_estado_ni_su_historial()
    {
        var otra = 0;
        _app.EnBd(db =>
        {
            otra = db.Comunas.First(c => !c.EsProvidencia).Id;
            db.Usuarios.Single(u => u.Id == _vecinoId).EstadoValidacion = "Pendiente";
            db.SaveChanges();
        });
        using var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsJsonAsync($"/api/admin/vecinos/{_vecinoId}", Vecino(otra))).StatusCode);
        _app.EnBd(db =>
        {
            Assert.Equal("Pendiente", db.Usuarios.Single(x => x.Id == _vecinoId).EstadoValidacion);
            Assert.Empty(db.ValidacionesCuenta);
            Assert.Empty(db.AuditoriaAccesoDatos.Where(x => x.Accion == "CambioEstado"));
        });
    }

    [Fact]
    public async Task Telefono_invalido_responde_400_sin_cambios()
    {
        using var admin = await AdminAsync();
        var r = await admin.PutAsJsonAsync($"/api/admin/vecinos/{_vecinoId}",
            new { nombreCompleto = "Vecino Prueba", telefono = "llamar al conserje", comunaId = _providencia });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        _app.EnBd(db => Assert.Empty(db.AuditoriaAccesoDatos.Where(x => x.Accion == "Rectificacion")));
    }

    [Fact]
    public async Task Rechaza_comuna_inexistente_cuenta_inactiva_y_cuentas_que_no_son_vecinos()
    {
        using var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/admin/vecinos/{_vecinoId}", Vecino(99_999))).StatusCode);
        var usuarioEmpresa = 0;
        _app.EnBd(db => usuarioEmpresa = db.Usuarios.Single(u => u.Email == EmailEmpresa).Id);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"/api/admin/vecinos/{usuarioEmpresa}", Vecino(_providencia))).StatusCode);

        _app.EnBd(db => { db.Usuarios.Single(u => u.Id == _vecinoId).Activo = false; db.SaveChanges(); });
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync($"/api/admin/vecinos/{_vecinoId}", Vecino(_providencia))).StatusCode);
        _app.EnBd(db => Assert.Empty(db.AuditoriaAccesoDatos.Where(x => x.Accion == "Rectificacion")));
    }

    [Fact]
    public async Task Corrige_el_perfil_de_la_empresa_sin_tocar_rut_ni_estado()
    {
        using var admin = await AdminAsync();
        var r = await admin.PutAsJsonAsync($"/api/admin/empresas/{_empresaId}", new
        {
            razonSocial = "Empresa Corregida SpA",
            sectorIndustrialId = _rubro,
            tipoEmpresa = "Pequeña",
            beneficios = "Seguro complementario",
            resenaEmpresa = "Reseña corregida por la OMIL.",
            modalidadContratacion = "EST",
            telefono = "+56 2 2345 6789",
            rutEmpresa = "76543210-3",             // fuera de la lista blanca: se ignora
            estadoValidacion = "Rechazada",
        });

        Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        _app.EnBd(db =>
        {
            var e = db.Empresas.Single(x => x.Id == _empresaId);
            Assert.Equal(("Empresa Corregida SpA", "Pequeña", "Seguro complementario"), (e.RazonSocial, e.TipoEmpresa, e.Beneficios));
            Assert.Equal(("Reseña corregida por la OMIL.", "EST"), (e.ResenaEmpresa, e.ModalidadContratacion));
            Assert.Equal("+56 2 2345 6789", db.Usuarios.Single(u => u.Id == e.UsuarioId).Telefono);
            Assert.Equal(("RE-EMP-1", "Aprobada"), (e.RutEmpresa, e.EstadoValidacion));
            Assert.Single(db.AuditoriaAccesoDatos.Where(x => x.Accion == "Rectificacion" && x.Recurso == "Empresa" && x.Finalidad == "RectificacionOMIL"));
        });
        var detalle = await admin.GetFromJsonAsync<JsonElement>($"/api/admin/empresas/{_empresaId}");
        Assert.Equal("+56 2 2345 6789", detalle.GetProperty("telefono").GetString());
    }

    [Fact]
    public async Task Empresa_con_rubro_inexistente_responde_400_e_id_desconocido_404()
    {
        using var admin = await AdminAsync();
        var cuerpo = new { razonSocial = "X SpA", sectorIndustrialId = 99_999, tipoEmpresa = "Micro" };
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/admin/empresas/{_empresaId}", cuerpo)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync("/api/admin/empresas/99999",
            new { razonSocial = "X SpA", sectorIndustrialId = _rubro, tipoEmpresa = "Micro" })).StatusCode);
        _app.EnBd(db => Assert.Equal("Empresa RE-EMP-1", db.Empresas.Single(x => x.Id == _empresaId).RazonSocial));
    }

    [Fact]
    public async Task Empresa_con_cuenta_desactivada_responde_403()
    {
        _app.EnBd(db => { db.Usuarios.Single(u => u.Email == EmailEmpresa).Activo = false; db.SaveChanges(); });
        using var admin = await AdminAsync();
        var r = await admin.PutAsJsonAsync($"/api/admin/empresas/{_empresaId}",
            new { razonSocial = "X SpA", sectorIndustrialId = _rubro, tipoEmpresa = "Micro" });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        _app.EnBd(db => Assert.Equal("Empresa RE-EMP-1", db.Empresas.Single(x => x.Id == _empresaId).RazonSocial));
    }

    [Fact]
    public async Task Solo_la_omil_puede_rectificar()
    {
        using var empresa = await _app.ClienteAutenticadoAsync(EmailEmpresa, Clave);
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);
        foreach (var cliente in new[] { empresa, vecino })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PutAsJsonAsync($"/api/admin/vecinos/{_vecinoId}", Vecino(_providencia))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PutAsJsonAsync($"/api/admin/empresas/{_empresaId}",
                new { razonSocial = "X SpA", sectorIndustrialId = _rubro, tipoEmpresa = "Micro" })).StatusCode);
        }
    }

    private static object Vecino(int comunaId) => new { nombreCompleto = "Vecino Prueba", comunaId };

    private Task<HttpClient> AdminAsync() => _app.ClienteAutenticadoAsync(EmailAdmin, Clave);
}
