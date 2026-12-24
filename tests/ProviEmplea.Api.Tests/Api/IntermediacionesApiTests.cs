using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Data;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Api;

public sealed class IntermediacionesApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string EmailVecino = "talento@intermediacion.invalid";
    private const string EmailAdmin = "admin@intermediacion.invalid";
    private const string EmailEmpresa = "empresa@intermediacion.invalid";
    private const string RutaEmpresa = "/api/empresa/intermediaciones";
    private readonly ApiFactory _app = new();
    private readonly string _codigoTalento;
    private readonly string _runTalento;
    private readonly int _rubro;

    public IntermediacionesApiTests()
    {
        _app.SembrarComunas();
        var rubro = _rubro = _app.SembrarRubros();
        string codigo = "";
        string run = "";
        _app.EnBd(db =>
        {
            codigo = DatosPrueba.CrearVecinoConPerfil(
                db, EmailVecino, "Analista", "Universitaria", 4,
                "C#, SQL", "Inglés", 900_000, ley21015: true,
                nombre: "Vecino Intermediacion");
            DatosPrueba.AutorizarContacto(db, EmailVecino);
            var perfilId = int.Parse(codigo[^6..]);
            db.PerfilesLaborales.Single(p => p.Id == perfilId).PortafolioUrl =
                "https://portfolio.example.invalid/proyectos";
            db.AntecedentesEducacionales.Add(new AntecedenteEducacional
            {
                PerfilLaboralId = perfilId,
                Titulo = "Analista programador",
                NivelEducacional = "Técnica",
                Institucion = "Institución que no debe mostrarse",
                FechaInicio = new DateOnly(2018, 1, 1),
                FechaTermino = new DateOnly(2020, 1, 1),
            });
            db.ExperienciasLaborales.Add(new ExperienciaLaboral
            {
                PerfilLaboralId = perfilId,
                Cargo = "Analista de sistemas",
                Empresa = "Empresa de prueba",
                Descripcion = "Mantenimiento de plataformas",
                FechaInicio = new DateOnly(2021, 1, 1),
                FechaTermino = new DateOnly(2024, 1, 1),
            });
            run = db.Usuarios.Single(u => u.Email == EmailVecino).Run;
            CrearEmpresa(db, rubro, EmailEmpresa, "I-EMP-1");
            DatosPrueba.CrearUsuario(
                db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada", nombre: "Admin OMIL");
            db.SaveChanges();
        });
        _codigoTalento = codigo;
        _runTalento = run;
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Empresa_crea_y_lista_solicitudes_sin_recibir_pii_y_bloquea_duplicados()
    {
        using var empresa = await EmpresaAsync();
        var body = SolicitudBody();

        var creada = await empresa.PostAsJsonAsync(RutaEmpresa, body);

        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var texto = await creada.Content.ReadAsStringAsync();
        Assert.DoesNotContain(EmailVecino, texto);
        Assert.DoesNotContain(_runTalento, texto);
        Assert.DoesNotContain("Vecino Intermediacion", texto);
        var solicitud = (await creada.Content.ReadFromJsonAsync<JsonElement>())[0];
        Assert.Equal(EstadosSolicitudTalento.NuevaSolicitud,
            solicitud.GetProperty("estado").GetString());
        Assert.Equal("Analista de sistemas", solicitud.GetProperty("cargoReferencia").GetString());

        var lista = await empresa.GetAsync(RutaEmpresa);
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        var listaTexto = await lista.Content.ReadAsStringAsync();
        Assert.DoesNotContain(EmailVecino, listaTexto);
        Assert.DoesNotContain(_runTalento, listaTexto);
        Assert.Contains(_codigoTalento, listaTexto);

        var duplicada = await empresa.PostAsJsonAsync(RutaEmpresa, body);
        Assert.Equal(HttpStatusCode.Conflict, duplicada.StatusCode);

        _app.EnBd(db =>
        {
            Assert.Single(db.SolicitudesTalento);
            var bitacora = Assert.Single(db.BitacoraIntermediacion);
            Assert.Equal(TiposAccionIntermediacion.Creacion, bitacora.TipoAccion);
            Assert.Equal("Empresa", bitacora.ActorRol);
            Assert.Equal(EstadosSolicitudTalento.NuevaSolicitud, bitacora.EstadoNuevo);
        });
    }

    [Fact]
    public async Task Bandeja_busca_por_dato_privado_sin_exponerlo_y_detalle_audita_acceso_pii()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        var solicitudId = await CrearSolicitudAsync(empresa);

        var lista = await admin.GetAsync(
            $"/api/omil/intermediaciones?estado=NuevaSolicitud&busqueda={Uri.EscapeDataString(_runTalento)}");
        Assert.Equal(HttpStatusCode.OK, lista.StatusCode);
        var listaTexto = await lista.Content.ReadAsStringAsync();
        Assert.Contains(_codigoTalento, listaTexto);
        Assert.DoesNotContain(_runTalento, listaTexto);
        Assert.DoesNotContain(EmailVecino, listaTexto);

        var detalleRespuesta = await admin.GetAsync($"/api/omil/intermediaciones/{solicitudId}");
        Assert.Equal(HttpStatusCode.OK, detalleRespuesta.StatusCode);
        var detalleTexto = await detalleRespuesta.Content.ReadAsStringAsync();
        var detalle = JsonDocument.Parse(detalleTexto).RootElement;
        Assert.Equal(_runTalento, detalle.GetProperty("talento").GetProperty("run").GetString());
        Assert.Equal(EmailVecino, detalle.GetProperty("talento").GetProperty("email").GetString());
        Assert.DoesNotContain("portfolio.example.invalid", detalleTexto);
        Assert.False(detalle.GetProperty("cvCiego").TryGetProperty("portafolioUrl", out _));
        Assert.Equal("Analista programador",
            detalle.GetProperty("cvCiego").GetProperty("antecedentesEducacionales")[0]
                .GetProperty("carrera").GetString());
        Assert.DoesNotContain("Institución que no debe mostrarse",
            await detalleRespuesta.Content.ReadAsStringAsync());
        Assert.Equal(EstadosSolicitudTalento.NuevaSolicitud,
            detalle.GetProperty("bitacora")[0].GetProperty("estadoNuevo").GetString());

        _app.EnBd(db =>
        {
            var acceso = Assert.Single(db.AuditoriaAccesosPii);
            Assert.Equal(solicitudId, acceso.IdSolicitud);
            Assert.Equal(int.Parse(_codigoTalento[^6..]), acceso.IdTalento);
            Assert.Equal("AdminOMIL", db.Usuarios.Single(u => u.Id == acceso.IdUsuarioOmil).TipoUsuario);
        });
    }

    [Fact]
    public async Task Cambios_de_estado_y_notas_respetan_transiciones_y_quedan_en_bitacora()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        var solicitudId = await CrearSolicitudAsync(empresa);

        var salto = await admin.PatchAsJsonAsync(
            $"/api/omil/intermediaciones/{solicitudId}/estado",
            new { estado = "DerivadoEmpresa", observacion = "Se deriva a la empresa." });
        Assert.Equal(HttpStatusCode.Conflict, salto.StatusCode);

        var gestion = await admin.PatchAsJsonAsync(
            $"/api/omil/intermediaciones/{solicitudId}/estado",
            new { estado = "EnGestion", observacion = "Se inicia el contacto con el talento." });
        Assert.Equal(HttpStatusCode.OK, gestion.StatusCode);
        Assert.Equal(EstadosSolicitudTalento.EnGestion,
            (await gestion.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("estado").GetString());

        var nota = await admin.PostAsJsonAsync(
            $"/api/omil/intermediaciones/{solicitudId}/bitacora",
            new { tipoAccion = "Llamada", observacion = "El talento confirma interés." });
        Assert.Equal(HttpStatusCode.Created, nota.StatusCode);

        var derivada = await admin.PatchAsJsonAsync(
            $"/api/omil/intermediaciones/{solicitudId}/estado",
            new { estado = "DerivadoEmpresa", observacion = "Se coordina entrevista con empresa." });
        Assert.Equal(HttpStatusCode.OK, derivada.StatusCode);

        var detalle = await admin.GetAsync($"/api/omil/intermediaciones/{solicitudId}");
        var bitacora = (await detalle.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("bitacora").EnumerateArray().ToArray();
        Assert.Equal(5, bitacora.Length);   // derivar entrega el contacto en el mismo paso
        Assert.Equal(TiposAccionIntermediacion.Creacion, bitacora[0].GetProperty("tipoAccion").GetString());
        Assert.Equal(TiposAccionIntermediacion.CambioEstado, bitacora[1].GetProperty("tipoAccion").GetString());
        Assert.Equal("Llamada", bitacora[2].GetProperty("tipoAccion").GetString());
        Assert.Equal(TiposAccionIntermediacion.Derivacion, bitacora[3].GetProperty("tipoAccion").GetString());
        Assert.Equal(TiposAccionIntermediacion.Otro, bitacora[4].GetProperty("tipoAccion").GetString());
        Assert.True(bitacora[0].GetProperty("fechaRegistro").GetDateTimeOffset()
            <= bitacora[3].GetProperty("fechaRegistro").GetDateTimeOffset());
    }

    [Fact]
    public async Task Cierre_exige_motivo_y_permite_una_nueva_solicitud()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        var solicitudId = await CrearSolicitudAsync(empresa);
        await admin.PatchAsJsonAsync(
            $"/api/omil/intermediaciones/{solicitudId}/estado",
            new { estado = "EnGestion", observacion = "Se inicia la gestión OMIL." });

        var sinMotivo = await admin.PatchAsJsonAsync(
            $"/api/omil/intermediaciones/{solicitudId}/estado",
            new { estado = "CerradoSinColocacion", observacion = "Se finaliza el caso." });
        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);

        var cierre = await admin.PatchAsJsonAsync(
            $"/api/omil/intermediaciones/{solicitudId}/estado",
            new
            {
                estado = "CerradoSinColocacion",
                observacion = "La gestión concluye sin contratación.",
                motivoCierre = "La persona no está disponible para el cargo.",
            });
        Assert.Equal(HttpStatusCode.OK, cierre.StatusCode);

        var nueva = await empresa.PostAsJsonAsync(RutaEmpresa, SolicitudBody());
        Assert.Equal(HttpStatusCode.Created, nueva.StatusCode);
        _app.EnBd(db => Assert.Equal(2, db.SolicitudesTalento.Count()));
    }

    [Fact]
    public async Task Revocar_consentimiento_bloquea_el_detalle_y_no_registra_acceso_pii()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);
        var solicitudId = await CrearSolicitudAsync(empresa);
        var revocacion = await vecino.PutAsJsonAsync(
            "/api/consentimientos/me/datos-personales", new { acepta = false });
        Assert.Equal(HttpStatusCode.OK, revocacion.StatusCode);

        var detalle = await admin.GetAsync($"/api/omil/intermediaciones/{solicitudId}");

        Assert.Equal(HttpStatusCode.Forbidden, detalle.StatusCode);
        _app.EnBd(db => Assert.Empty(db.AuditoriaAccesosPii));
    }

    // ---------- Etapas de la empresa y notas internas (T-04) ----------

    // Entrada: caso nuevo y luego derivado. Acción: la empresa registra Contactado y Entrevista.
    // Resultado: 409 antes de la derivación; después 200, visible para la OMIL con actor Empresa y
    // fuera de la línea de tiempo del vecino; la OMIL puede colocar aunque haya etapa.
    [Fact]
    public async Task Empresa_registra_etapas_solo_en_casos_derivados()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);
        var id = await CrearSolicitudAsync(empresa);
        var ruta = $"{RutaEmpresa}/{id}/etapa";

        Assert.Equal(HttpStatusCode.Conflict, (await empresa.PatchAsJsonAsync(ruta, new { etapa = "Contactado" })).StatusCode);
        await DerivarAsync(admin, id);
        Assert.Equal(HttpStatusCode.OK, (await empresa.PatchAsJsonAsync(ruta, new { etapa = "Contactado" })).StatusCode);
        var entrevista = await empresa.PatchAsJsonAsync(ruta, new { etapa = "Entrevista" });
        var invalida = await empresa.PatchAsJsonAsync(ruta, new { etapa = "Contratado" });

        Assert.Equal("Entrevista", (await entrevista.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("etapaEmpresa").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
        var lista = await (await empresa.GetAsync(RutaEmpresa)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Entrevista", lista.GetProperty("resultados")[0].GetProperty("etapaEmpresa").GetString());
        var detalle = await (await admin.GetAsync($"/api/omil/intermediaciones/{id}")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Entrevista", detalle.GetProperty("etapaEmpresa").GetString());
        Assert.Equal(2, detalle.GetProperty("bitacora").EnumerateArray().Count(b => b.GetProperty("actorRol").GetString() == "Empresa"
            && b.GetProperty("observacion").GetString()!.StartsWith("Etapa de la empresa")));
        var timeline = await (await vecino.GetAsync($"/api/vecinos/me/intermediaciones/{id}")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("Etapa", timeline);

        await empresa.PatchAsJsonAsync(ruta, new { etapa = "Seleccionado" });
        var colocado = await admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{id}/estado",
            new { estado = "Colocado", observacion = "La empresa confirma la contratación." });
        Assert.Equal(HttpStatusCode.OK, colocado.StatusCode);
        _app.EnBd(db => Assert.Equal("Seleccionado", db.SolicitudesTalento.Single(s => s.Id == id).EtapaEmpresa));
    }

    // Entrada: caso derivado. Acción: la empresa lo descarta sin motivo y luego con motivo.
    // Resultado: 400 y luego cierre con bitácora, aviso neutro al vecino (sin el motivo) y el
    // talento queda libre para una nueva solicitud; un segundo descarte da 409.
    [Fact]
    public async Task Empresa_descarta_con_motivo_y_libera_al_talento()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        var id = await CrearSolicitudAsync(empresa);
        await DerivarAsync(admin, id);
        var ruta = $"{RutaEmpresa}/{id}/etapa";
        const string motivo = "El perfil no calza con el turno requerido.";

        var sinMotivo = await empresa.PatchAsJsonAsync(ruta, new { etapa = "NoSeleccionado" });
        var descarte = await empresa.PatchAsJsonAsync(ruta, new { etapa = "NoSeleccionado", motivoCierre = motivo });
        var otraVez = await empresa.PatchAsJsonAsync(ruta, new { etapa = "NoSeleccionado", motivoCierre = motivo });

        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);
        Assert.Equal(EstadosSolicitudTalento.CerradoSinColocacion,
            (await descarte.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("estado").GetString());
        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
        _app.EnBd(db =>
        {
            var s = db.SolicitudesTalento.Single(x => x.Id == id);
            Assert.False(s.ProcesoActivo);
            Assert.Equal(motivo, s.MotivoCierre);
            Assert.Contains(db.BitacoraIntermediacion, b => b.IdSolicitud == id && b.ActorRol == "Empresa"
                && b.EstadoNuevo == EstadosSolicitudTalento.CerradoSinColocacion);
            var aviso = db.NotificacionesIntermediacion.Where(n => n.IdSolicitud == id).OrderBy(n => n.Id).Last();
            Assert.Equal("El proceso finalizó sin colocación.", aviso.Mensaje);
            Assert.Contains(db.AuditoriaAccesoDatos, a => a.ActorRol == "Empresa" && a.RecursoId == id.ToString());
        });
        Assert.Equal(HttpStatusCode.Created, (await empresa.PostAsJsonAsync(RutaEmpresa, SolicitudBody())).StatusCode);
    }

    // Entrada: un caso que descarta la empresa y otro que cierra la OMIL. Acción: listar la bandeja.
    // Resultado: ambos quedan CerradoSinColocacion, pero solo el primero figura como descartado (T-08).
    [Fact]
    public async Task Bandeja_distingue_el_descarte_de_la_empresa_del_cierre_omil()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        const string motivo = "El perfil no calza con el turno requerido.";
        var descartada = await CrearSolicitudAsync(empresa);
        await DerivarAsync(admin, descartada);
        (await empresa.PatchAsJsonAsync($"{RutaEmpresa}/{descartada}/etapa",
            new { etapa = "NoSeleccionado", motivoCierre = motivo })).EnsureSuccessStatusCode();
        var cerrada = await CrearSolicitudAsync(empresa);
        await DerivarAsync(admin, cerrada);
        (await admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{cerrada}/estado",
            new { estado = "CerradoSinColocacion", observacion = "Se finaliza el caso.", motivoCierre = motivo })).EnsureSuccessStatusCode();

        var pagina = await admin.GetFromJsonAsync<JsonElement>("/api/omil/intermediaciones");
        var porId = pagina.GetProperty("solicitudes").GetProperty("resultados").EnumerateArray()
            .ToDictionary(s => s.GetProperty("id").GetInt32());

        Assert.All(porId.Values, s => Assert.Equal("CerradoSinColocacion", s.GetProperty("estado").GetString()));
        Assert.True(porId[descartada].GetProperty("descartadoPorEmpresa").GetBoolean());
        Assert.False(porId[cerrada].GetProperty("descartadoPorEmpresa").GetBoolean());
    }

    // Entrada: nota de la empresa dueña del caso. Acción: leerla como otra empresa, la OMIL y el vecino.
    // Resultado: solo la empresa dueña la ve; las demás reciben 404 o no la encuentran en sus vistas.
    [Fact]
    public async Task Notas_internas_solo_las_ve_la_empresa_del_caso()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);
        _app.EnBd(db => CrearEmpresa(db, _rubro, "otra@intermediacion.invalid", "I-EMP-2"));
        using var otra = await _app.ClienteAutenticadoAsync("otra@intermediacion.invalid", Clave);
        var id = await CrearSolicitudAsync(empresa);
        var ruta = $"{RutaEmpresa}/{id}/notas";
        const string texto = "Revisar disponibilidad para turno de tarde.";

        var creada = await empresa.PostAsJsonAsync(ruta, new { texto });
        var corta = await empresa.PostAsJsonAsync(ruta, new { texto = "ok   " });   // largo 5, recortado 2

        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, corta.StatusCode);
        var notas = await (await empresa.GetAsync(ruta)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(texto, notas[0].GetProperty("texto").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await otra.GetAsync(ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otra.PostAsJsonAsync(ruta, new { texto })).StatusCode);
        Assert.DoesNotContain(texto, await (await admin.GetAsync($"/api/omil/intermediaciones/{id}")).Content.ReadAsStringAsync());
        Assert.DoesNotContain(texto, await (await vecino.GetAsync($"/api/vecinos/me/intermediaciones/{id}")).Content.ReadAsStringAsync());
    }

    // Entrada: dos empresas con la misma razón social piden al mismo talento; una registra etapa.
    // Acción: la OMIL filtra la bandeja por el id de cada empresa.
    // Resultado: cada filtro trae solo su caso, con empresaId y etapa (T-08).
    [Fact]
    public async Task Bandeja_filtra_por_empresa_sin_mezclar_razones_sociales_iguales()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        _app.EnBd(db => CrearEmpresa(db, _rubro, "otra@intermediacion.invalid", "I-EMP-2"));
        using var otra = await _app.ClienteAutenticadoAsync("otra@intermediacion.invalid", Clave);
        var propia = await CrearSolicitudAsync(empresa);
        var ajena = await CrearSolicitudAsync(otra);
        await DerivarAsync(admin, propia);
        await empresa.PatchAsJsonAsync($"{RutaEmpresa}/{propia}/etapa", new { etapa = "Entrevista" });
        var (idPropia, idAjena) = (0, 0);
        _app.EnBd(db =>
        {
            idPropia = db.SolicitudesTalento.Single(s => s.Id == propia).EmpresaId;
            idAjena = db.SolicitudesTalento.Single(s => s.Id == ajena).EmpresaId;
        });

        var filtrada = (await (await admin.GetAsync($"/api/omil/intermediaciones?empresaId={idPropia}"))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("solicitudes").GetProperty("resultados");
        var otraFiltrada = (await (await admin.GetAsync($"/api/omil/intermediaciones?empresaId={idAjena}"))
            .Content.ReadFromJsonAsync<JsonElement>()).GetProperty("solicitudes").GetProperty("resultados");

        var fila = Assert.Single(filtrada.EnumerateArray());
        Assert.Equal(propia, fila.GetProperty("id").GetInt32());
        Assert.Equal(idPropia, fila.GetProperty("empresaId").GetInt32());
        Assert.Equal("Entrevista", fila.GetProperty("etapaEmpresa").GetString());
        Assert.Equal(ajena, Assert.Single(otraFiltrada.EnumerateArray()).GetProperty("id").GetInt32());
        var opciones = await (await admin.GetAsync("/api/omil/intermediaciones/empresas")).Content.ReadAsStringAsync();
        Assert.Contains("I-EMP-2", opciones);
        Assert.DoesNotContain("@", opciones);   // solo empresa: sin correos de personas
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync("/api/omil/intermediaciones/empresas")).StatusCode);
    }

    // ---------- Mensajes empresa <-> OMIL (T-05) ----------

    // Entrada: caso abierto. Acción: la empresa escribe, la OMIL lee y responde, la empresa lee.
    // Resultado: cada bandeja cuenta los no leídos del otro rol y al abrir la conversación bajan a 0.
    [Fact]
    public async Task Mensajes_van_y_vuelven_con_contador_de_no_leidos()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        var id = await CrearSolicitudAsync(empresa);
        var rutaEmpresa = $"{RutaEmpresa}/{id}/mensajes";
        var rutaOmil = $"/api/omil/intermediaciones/{id}/mensajes";

        Assert.Equal(HttpStatusCode.Created, (await empresa.PostAsJsonAsync(rutaEmpresa, new { contenido = "¿Hay novedades del caso?" })).StatusCode);
        Assert.Equal(1, await NoLeidosOmilAsync(admin, id));
        var conversacion = await (await admin.GetAsync(rutaOmil)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Empresa", conversacion[0].GetProperty("rolRemitente").GetString());
        Assert.Equal(0, await NoLeidosOmilAsync(admin, id));

        Assert.Equal(HttpStatusCode.Created, (await admin.PostAsJsonAsync(rutaOmil, new { contenido = "Coordinamos la entrevista esta semana." })).StatusCode);
        Assert.Equal(1, await NoLeidosEmpresaAsync(empresa));
        var vista = await (await empresa.GetAsync(rutaEmpresa)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, vista.GetArrayLength());
        Assert.Equal(0, await NoLeidosEmpresaAsync(empresa));
    }

    // Entrada: mensajes con datos del vecino, de otra empresa, del vecino y sobre un caso cerrado.
    // Resultado: 400 (DetectorPii), 404, 403 y 409; la empresa nunca recibe datos del vecino.
    [Fact]
    public async Task Mensajes_bloquean_datos_del_vecino_y_accesos_ajenos()
    {
        using var empresa = await EmpresaAsync();
        using var admin = await AdminAsync();
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);
        _app.EnBd(db => CrearEmpresa(db, _rubro, "otra@intermediacion.invalid", "I-EMP-2"));
        using var otra = await _app.ClienteAutenticadoAsync("otra@intermediacion.invalid", Clave);
        var id = await CrearSolicitudAsync(empresa);
        var rutaOmil = $"/api/omil/intermediaciones/{id}/mensajes";

        foreach (var filtracion in new[] { $"Escríbele a {EmailVecino}", "Se llama Vecino Intermediacion", "Llamar al +56 9 8765 4321", "a ", "   " })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PostAsJsonAsync(rutaOmil, new { contenido = filtracion })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await otra.GetAsync($"{RutaEmpresa}/{id}/mensajes")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await vecino.GetAsync(rutaOmil)).StatusCode);
        _app.EnBd(db => Assert.Empty(db.MensajesIntermediacion));

        await admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{id}/estado", new
        {
            estado = "CerradoSinColocacion", observacion = "Cierre de prueba.", motivoCierre = "La empresa ya cubrió el cargo.",
        });
        Assert.Equal(HttpStatusCode.Conflict,
            (await empresa.PostAsJsonAsync($"{RutaEmpresa}/{id}/mensajes", new { contenido = "¿Sigue abierto?" })).StatusCode);
    }

    private static async Task<int> NoLeidosOmilAsync(HttpClient admin, int id) =>
        (await (await admin.GetAsync("/api/omil/intermediaciones")).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("solicitudes").GetProperty("resultados").EnumerateArray()
            .Single(s => s.GetProperty("id").GetInt32() == id).GetProperty("mensajesNoLeidos").GetInt32();

    private static async Task<int> NoLeidosEmpresaAsync(HttpClient empresa) =>
        (await (await empresa.GetAsync(RutaEmpresa)).Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("resultados")[0].GetProperty("mensajesNoLeidos").GetInt32();

    private static async Task DerivarAsync(HttpClient admin, int id)
    {
        foreach (var estado in new[] { "EnGestion", "DerivadoEmpresa" })
            Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{id}/estado",
                new { estado, observacion = "Avance de la gestión OMIL." })).StatusCode);
    }

    private async Task<HttpClient> EmpresaAsync() =>
        await _app.ClienteAutenticadoAsync(EmailEmpresa, Clave);

    private Task<HttpClient> AdminAsync() =>
        _app.ClienteAutenticadoAsync(EmailAdmin, Clave);

    private async Task<int> CrearSolicitudAsync(HttpClient empresa)
    {
        var respuesta = await empresa.PostAsJsonAsync(RutaEmpresa, SolicitudBody());
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<JsonElement>())[0]
            .GetProperty("id").GetInt32();
    }

    private object SolicitudBody() => new
    {
        solicitudes = new[]
        {
            new
            {
                codigoTalento = _codigoTalento,
                cargoReferencia = "Analista de sistemas",
                mensajeEmpresa = "Solicitamos apoyo OMIL para coordinar una entrevista.",
            },
        },
    };

    private static void CrearEmpresa(ApplicationDbContext db, int rubro, string email, string rut)
    {
        var usuarioId = DatosPrueba.CrearUsuario(
            db, email, Clave, tipo: "Empresa", estado: "Aprobada", nombre: "Contacto Empresa");
        var empresa = new Empresa
        {
            UsuarioId = usuarioId,
            RutEmpresa = rut,
            RazonSocial = "Empresa Intermediacion",
            SectorIndustrialId = rubro,
            EstadoValidacion = EstadosValidacion.Aprobada,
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
