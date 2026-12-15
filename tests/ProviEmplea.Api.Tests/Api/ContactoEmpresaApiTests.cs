using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>Entrega del contacto del talento a la empresa derivada (V27).</summary>
public sealed class ContactoEmpresaApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string EmailVecino = "talento@contacto.invalid";
    private const string EmailAdmin = "admin@contacto.invalid";
    private const string EmailEmpresa = "empresa@contacto.invalid";
    private const string EmailOtra = "otra@contacto.invalid";
    private const string Nombre = "Rosalinda Quiroga";
    private const string Telefono = "+56 9 8765 4321";
    private const string Consentir = "/api/consentimientos/me/contacto-empresas";
    private readonly ApiFactory _app = new();
    private readonly string _codigo;

    public ContactoEmpresaApiTests()
    {
        _app.SembrarComunas();
        var rubro = _app.SembrarRubros();
        var codigo = "";
        _app.EnBd(db =>
        {
            codigo = DatosPrueba.CrearVecinoConPerfil(db, EmailVecino, "Analista", "Universitaria", 4,
                "C#, SQL", "Inglés", 900_000, nombre: Nombre);
            db.Usuarios.Single(u => u.Email == EmailVecino).Telefono = Telefono;
            DatosPrueba.CrearEmpresa(db, rubro, EmailEmpresa, "CON-EMP-1", aprobada: true);
            DatosPrueba.CrearEmpresa(db, rubro, EmailOtra, "CON-EMP-2", aprobada: true);
            DatosPrueba.CrearUsuario(db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada", nombre: "Ejecutiva Prueba");
            db.SaveChanges();
        });
        _codigo = codigo;
    }

    public void Dispose() => _app.Dispose();

    // Entrada: talento que autoriza. Acción: la OMIL deriva compartiendo y la empresa consulta dos veces.
    // Resultado: la empresa recibe solo nombre, correo y teléfono; otra empresa, 404; el talento ve un aviso
    // con la empresa; quedan el responsable y una auditoría por consulta; la bitácora no lleva los datos.
    [Fact]
    public async Task La_empresa_derivada_ve_el_contacto_y_cada_consulta_queda_registrada()
    {
        using var empresa = await ClienteAsync(EmailEmpresa);
        using var otra = await ClienteAsync(EmailOtra);
        using var admin = await ClienteAsync(EmailAdmin);
        using var vecino = await ClienteAsync(EmailVecino);
        await AutorizarAsync(vecino, true);
        var id = await CasoEnGestionAsync(empresa, admin);

        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync(Ruta(id))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await DerivarAsync(admin, id, compartir: true)).StatusCode);

        var respuesta = await empresa.GetAsync(Ruta(id));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.True(respuesta.Headers.CacheControl!.NoStore);
        var contacto = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(["email", "nombreCompleto", "telefono"], contacto.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal((Nombre, EmailVecino, Telefono), (contacto.GetProperty("nombreCompleto").GetString(),
            contacto.GetProperty("email").GetString(), contacto.GetProperty("telefono").GetString()));
        Assert.Equal(HttpStatusCode.OK, (await empresa.GetAsync(Ruta(id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otra.GetAsync(Ruta(id))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await vecino.GetAsync(Ruta(id))).StatusCode);

        // El listado solo indica que hay un contacto: los datos salen por la ruta que audita.
        var lista = await empresa.GetStringAsync("/api/empresa/intermediaciones");
        Assert.Contains("\"contactoDisponible\":true", lista);
        Assert.DoesNotContain(EmailVecino, lista);
        var etapa = await empresa.PatchAsJsonAsync($"/api/empresa/intermediaciones/{id}/etapa", new { etapa = "Contactado" });
        Assert.True((await etapa.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("contactoDisponible").GetBoolean());

        var detalle = await admin.GetFromJsonAsync<JsonElement>($"/api/omil/intermediaciones/{id}");
        Assert.Equal("Ejecutiva Prueba", detalle.GetProperty("contactoCompartidoPor").GetString());
        var proceso = await vecino.GetStringAsync($"/api/vecinos/me/intermediaciones/{id}");
        Assert.Contains("ActualizacionOMIL", proceso);
        _app.EnBd(db =>
        {
            var razon = db.Empresas.Single(e => e.RutEmpresa == "CON-EMP-1").RazonSocial;
            Assert.Contains(db.NotificacionesIntermediacion, n => n.IdSolicitud == id
                && n.Titulo == "Compartimos tu contacto con una empresa" && n.Mensaje.Contains(razon));
            Assert.Equal(2, db.AuditoriaAccesoDatos.Count(a => a.Accion == "ConsultaContactoTalento" && a.RecursoId == id.ToString()));
            Assert.Single(db.AuditoriaAccesoDatos.Where(a => a.Accion == "ContactoTalentoCompartido"));
            Assert.DoesNotContain(db.BitacoraIntermediacion.AsEnumerable(), b =>
                $"{b.Observacion} {b.ObservacionTalento}".Contains(EmailVecino) || $"{b.Observacion} {b.ObservacionTalento}".Contains(Nombre));
        });
    }

    // Entrada: talento que nunca autorizó. Acción: derivar compartiendo y luego sin compartir.
    // Resultado: 409 sin cambiar el caso; después se deriva, pero la empresa no accede al contacto.
    [Fact]
    public async Task Sin_autorizacion_se_deriva_sin_contacto()
    {
        using var empresa = await ClienteAsync(EmailEmpresa);
        using var admin = await ClienteAsync(EmailAdmin);
        var id = await CasoEnGestionAsync(empresa, admin);

        Assert.Equal(HttpStatusCode.Conflict, (await DerivarAsync(admin, id, compartir: true)).StatusCode);
        _app.EnBd(db => Assert.Equal(EstadosSolicitudTalento.EnGestion, db.SolicitudesTalento.Single().Estado));
        Assert.Equal(HttpStatusCode.OK, (await DerivarAsync(admin, id, compartir: false)).StatusCode);

        // Autorizar después no entrega nada por sí solo: la OMIL no lo compartió.
        using var vecino = await ClienteAsync(EmailVecino);
        await AutorizarAsync(vecino, true);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync(Ruta(id))).StatusCode);
        _app.EnBd(db => Assert.DoesNotContain(db.AuditoriaAccesoDatos, a => a.Accion == "ConsultaContactoTalento"));
    }

    // Entrada: contacto ya compartido. Acción: el talento revoca una autorización, o el caso termina.
    // Resultado: la empresa deja de ver los datos de inmediato.
    [Theory]
    [InlineData("contacto-empresas")]
    [InlineData("datos-personales")]
    [InlineData("Colocado")]
    [InlineData("CerradoSinColocacion")]
    public async Task El_contacto_deja_de_verse_al_revocar_o_terminar_el_caso(string causa)
    {
        using var empresa = await ClienteAsync(EmailEmpresa);
        using var admin = await ClienteAsync(EmailAdmin);
        using var vecino = await ClienteAsync(EmailVecino);
        await AutorizarAsync(vecino, true);
        var id = await CasoEnGestionAsync(empresa, admin);
        (await DerivarAsync(admin, id, compartir: true)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await empresa.GetAsync(Ruta(id))).StatusCode);

        var cambio = causa.Contains('-')
            ? await vecino.PutAsJsonAsync($"/api/consentimientos/me/{causa}", new { acepta = false })
            : await admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{id}/estado",
                new { estado = causa, observacion = "Se termina el caso.", motivoCierre = "El proceso terminó sin acuerdo." });
        Assert.Equal(HttpStatusCode.OK, cambio.StatusCode);

        var respuesta = await empresa.GetAsync(Ruta(id));
        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.DoesNotContain(EmailVecino, await respuesta.Content.ReadAsStringAsync());
        Assert.Contains("\"contactoDisponible\":false", await empresa.GetStringAsync("/api/empresa/intermediaciones"));
    }

    // Entrada: talento sin teléfono ni correo, y luego solo con correo. Acción: derivar compartiendo.
    // Resultado: sin cómo contactarlo, 409; después el aviso nombra solo lo entregado.
    [Fact]
    public async Task El_aviso_nombra_solo_los_datos_que_existen()
    {
        using var empresa = await ClienteAsync(EmailEmpresa);
        using var admin = await ClienteAsync(EmailAdmin);
        using var vecino = await ClienteAsync(EmailVecino);
        await AutorizarAsync(vecino, true);
        var id = await CasoEnGestionAsync(empresa, admin);

        CambiarContacto(null, null);
        Assert.Equal(HttpStatusCode.Conflict, (await DerivarAsync(admin, id, compartir: true)).StatusCode);
        CambiarContacto(EmailVecino, null);
        Assert.Equal(HttpStatusCode.OK, (await DerivarAsync(admin, id, compartir: true)).StatusCode);

        _app.EnBd(db => Assert.Contains(db.NotificacionesIntermediacion,
            n => n.Mensaje.StartsWith("La OMIL compartió tu nombre y correo con")));
    }

    // Entrada: caso derivado sin contacto. Acción: el talento autoriza después y la OMIL comparte; luego
    // retira y vuelve a autorizar. Resultado: 409 sin autorización o repetido; la empresa lo ve tras compartir;
    // volver a autorizar no lo muestra solo: hay que compartir otra vez, con un aviso nuevo.
    [Fact]
    public async Task La_omil_comparte_despues_de_derivar_y_una_nueva_autorizacion_exige_compartir_otra_vez()
    {
        using var empresa = await ClienteAsync(EmailEmpresa);
        using var admin = await ClienteAsync(EmailAdmin);
        using var vecino = await ClienteAsync(EmailVecino);
        var id = await CasoEnGestionAsync(empresa, admin);
        var compartir = $"/api/omil/intermediaciones/{id}/contacto";

        await AutorizarAsync(vecino, true);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync(compartir, null)).StatusCode);   // aún no derivado
        await AutorizarAsync(vecino, false);
        Assert.Equal(HttpStatusCode.OK, (await DerivarAsync(admin, id, compartir: false)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync(compartir, null)).StatusCode);   // sin autorización
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.PostAsync(compartir, null)).StatusCode);

        await AutorizarAsync(vecino, true);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync(compartir, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync(compartir, null)).StatusCode);   // repetido
        Assert.Equal(HttpStatusCode.OK, (await empresa.GetAsync(Ruta(id))).StatusCode);

        await AutorizarAsync(vecino, false);
        await AutorizarAsync(vecino, true);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync(Ruta(id))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync(compartir, null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await empresa.GetAsync(Ruta(id))).StatusCode);
        _app.EnBd(db => Assert.Equal(2, db.NotificacionesIntermediacion.Count(n => n.Titulo == "Compartimos tu contacto con una empresa")));
    }

    // Entrada: persona sin clave propia con un caso derivado. Acción: la OMIL registra la autorización firmada,
    // comparte y luego registra su retiro. Resultado: queda el respaldo, el origen y el ejecutivo; tras el
    // retiro la empresa deja de ver los datos.
    [Fact]
    public async Task La_omil_registra_la_autorizacion_firmada_de_quien_no_tiene_clave()
    {
        using var empresa = await ClienteAsync(EmailEmpresa);
        using var admin = await ClienteAsync(EmailAdmin);
        var id = await CasoEnGestionAsync(empresa, admin);
        (await DerivarAsync(admin, id, compartir: false)).EnsureSuccessStatusCode();
        var vecinoId = 0;
        _app.EnBd(db =>
        {
            var u = db.Usuarios.Single(x => x.Email == EmailVecino);
            u.PasswordHash = null;
            vecinoId = u.Id;
            db.SaveChanges();
        });
        var ruta = $"/api/admin/vecinos/{vecinoId}/contacto-empresas";

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(ruta, new { acepta = true, respaldo = "" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.PutAsJsonAsync(ruta, new { acepta = true, respaldo = "Folio 45" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(ruta, new { acepta = true, respaldo = "Folio 45" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PutAsJsonAsync(ruta, new { acepta = true, respaldo = "Folio 45" })).StatusCode);
        var ficha = await admin.GetFromJsonAsync<JsonElement>($"/api/admin/vecinos/{vecinoId}");
        Assert.True(ficha.GetProperty("contactoEmpresasAutorizado").GetBoolean());

        (await admin.PostAsync($"/api/omil/intermediaciones/{id}/contacto", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await empresa.GetAsync(Ruta(id))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync(ruta, new { acepta = false, respaldo = "Folio 46" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync(Ruta(id))).StatusCode);

        _app.EnBd(db =>
        {
            var firmas = db.Consentimientos.Where(c => c.UsuarioId == vecinoId && c.Tipo == "ContactoEmpresas").OrderBy(c => c.Id).ToList();
            Assert.Equal([(true, "Folio 45"), (false, "Folio 46")], firmas.Select(c => (c.Aceptado, c.Respaldo!)));
            Assert.All(firmas, c => Assert.Equal("AtencionPresencialOMIL", c.Origen));
            var adminId = db.Usuarios.Single(u => u.Email == EmailAdmin).Id;
            Assert.Equal(2, db.AuditoriaAccesoDatos.Count(a => a.ActorUsuarioId == adminId && a.RecursoId == $"ContactoEmpresas:{vecinoId}"));
        });
    }

    // Entrada: talento con clave propia que no ha autorizado. Acción: la OMIL intenta registrarlo por él.
    // Resultado: 409 y ninguna autorización guardada.
    [Fact]
    public async Task La_omil_no_decide_por_quien_tiene_su_propia_clave()
    {
        using var admin = await ClienteAsync(EmailAdmin);
        var vecinoId = 0;
        _app.EnBd(db => vecinoId = db.Usuarios.Single(x => x.Email == EmailVecino).Id);

        var r = await admin.PutAsJsonAsync($"/api/admin/vecinos/{vecinoId}/contacto-empresas", new { acepta = true, respaldo = "Folio 45" });

        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        _app.EnBd(db => Assert.DoesNotContain(db.Consentimientos, c => c.Tipo == "ContactoEmpresas"));
    }

    // Entrada: compartir en una transición que no es la derivación; una empresa que intenta autorizar.
    // Resultado: 400 y 403.
    [Fact]
    public async Task Solo_se_comparte_al_derivar_y_solo_autoriza_el_talento()
    {
        using var empresa = await ClienteAsync(EmailEmpresa);
        using var admin = await ClienteAsync(EmailAdmin);
        var id = await CasoEnGestionAsync(empresa, admin);

        var cierre = await admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{id}/estado", new
        {
            estado = "CerradoSinColocacion",
            observacion = "Se cierra.",
            motivoCierre = "Cierre de prueba del caso.",
            compartirContacto = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, cierre.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.PutAsJsonAsync(Consentir, new { acepta = true })).StatusCode);
    }

    private static string Ruta(int id) => $"/api/empresa/intermediaciones/{id}/contacto";

    private Task<HttpClient> ClienteAsync(string email) => _app.ClienteAutenticadoAsync(email, Clave);

    private void CambiarContacto(string? email, string? telefono) => _app.EnBd(db =>
    {
        var usuario = db.Usuarios.Single(u => u.NombreCompleto == Nombre);
        usuario.Email = email;
        usuario.Telefono = telefono;
        db.SaveChanges();
    });

    private static async Task AutorizarAsync(HttpClient vecino, bool acepta) =>
        Assert.Equal(HttpStatusCode.OK, (await vecino.PutAsJsonAsync(Consentir, new { acepta })).StatusCode);

    private static Task<HttpResponseMessage> DerivarAsync(HttpClient admin, int id, bool compartir) =>
        admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{id}/estado",
            new { estado = "DerivadoEmpresa", observacion = "Se deriva a la empresa.", compartirContacto = compartir });

    private async Task<int> CasoEnGestionAsync(HttpClient empresa, HttpClient admin)
    {
        var creada = await empresa.PostAsJsonAsync("/api/empresa/intermediaciones",
            new { solicitudes = new[] { new { codigoTalento = _codigo } } });
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var id = (await creada.Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("id").GetInt32();
        (await admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{id}/estado",
            new { estado = "EnGestion", observacion = "Se inicia la gestión." })).EnsureSuccessStatusCode();
        return id;
    }
}
