using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Data;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// GET /api/talentos (PB_11, RF_04): búsqueda con filtros combinados y paginación sobre la
/// vitrina anonimizada, solo para empresas aprobadas por la OMIL.
/// </summary>
public sealed class VitrinaApiTests : IDisposable
{
    private const string Ruta = "/api/talentos";
    private const string Clave = "Clave2026!";

    private readonly ApiFactory _app = new();
    private readonly string _analista;   // 5 años, Universitaria, C# + SQL Server, Inglés avanzado, $950.000
    private readonly string _tecnico;    // 2 años, Técnica, Redes, Inglés básico, $600.000, Ley 21.015
    private readonly string _contadora;  // 8 años, Universitaria, Excel + SAP, sin idiomas, sin renta

    public VitrinaApiTests()
    {
        _app.SembrarComunas();
        _app.SembrarRubros();
        string a = "", t = "", c = "";
        _app.EnBd(db =>
        {
            a = DatosPrueba.CrearVecinoConPerfil(db, "ana@test.cl", "Analista programador", "Universitaria", 5,
                "C#, SQL Server", "Inglés", 950_000, nombre: "Ana Rojas");
            t = DatosPrueba.CrearVecinoConPerfil(db, "tito@test.cl", "Técnico en redes", "Técnica", 2,
                "Redes, Soporte TI", "Inglés", 600_000, ley21015: true, nombre: "Tito Soto");
            c = DatosPrueba.CrearVecinoConPerfil(db, "carla@test.cl", "Contadora", "Universitaria", 8,
                "Excel, SAP", null, null, nombre: "Carla Díaz");
            var perfilId = int.Parse(a[^6..]);
            var perfil = db.PerfilesLaborales.Single(p => p.Id == perfilId);
            perfil.ResumenLaboral = "Desarrolladora con experiencia en servicios web";
            perfil.PortafolioUrl = "https://portfolio.example.invalid/private";
            db.IdiomasPerfil.Single(i => i.PerfilLaboralId == perfilId).Nivel = "Avanzado";
            var perfilTecnico = db.PerfilesLaborales.Single(p => p.Usuario.Email == "tito@test.cl");
            db.IdiomasPerfil.Single(i => i.PerfilLaboralId == perfilTecnico.Id).Nivel = "Básico";
            db.AntecedentesEducacionales.Add(new()
            {
                PerfilLaboralId = perfilId,
                Titulo = "Analista programador",
                NivelEducacional = "Técnica",
                Institucion = "Instituto Reservado",
                FechaInicio = new DateOnly(2018, 3, 1),
                FechaTermino = new DateOnly(2020, 12, 1),
            });
            db.CursosComplementarios.Add(new()
            {
                PerfilLaboralId = perfilId,
                Nombre = "Curso de SQL avanzado",
                AnioObtencion = 2023,
            });
            db.ExperienciasLaborales.Add(new()
            {
                PerfilLaboralId = perfilId,
                Cargo = "Desarrollador backend",
                Empresa = "Empresa Reservada",
                Descripcion = "Implementación de servicios",
                FechaInicio = new DateOnly(2021, 1, 1),
                FechaTermino = new DateOnly(2024, 12, 1),
            });
            db.SaveChanges();
            // No debe aparecer: cuenta desactivada.
            DatosPrueba.CrearVecinoConPerfil(db, "inactivo@test.cl", "Analista QA", "Universitaria", 10,
                "C#", "Inglés", 900_000, activo: false);
        });
        (_analista, _tecnico, _contadora) = (a, t, c);
    }

    public void Dispose() => _app.Dispose();

    /// <summary>Registra una empresa por la API y, si se indica, la aprueba como lo haría la OMIL.</summary>
    private async Task<HttpClient> EmpresaAsync(bool aprobada = true, string email = "admin@andes.cl",
        string rut = "76.123.456-0", string run = "12.345.678-5")
    {
        int comuna = 0, rubro = 0;
        _app.EnBd(db => { comuna = DatosPrueba.SembrarComunas(db); rubro = DatosPrueba.SembrarRubros(db); });
        var registro = await _app.CreateClient().PostAsJsonAsync("/api/empresas/registro", new
        {
            run, nombreCompleto = "Admin Empresa", email, password = Clave, rutEmpresa = rut,
            razonSocial = "Andes SpA", sectorIndustrialId = rubro, comunaId = comuna, tipoEmpresa = "Mediana",
            aceptaTratamientoDatos = true,
        });
        registro.EnsureSuccessStatusCode();
        if (aprobada)
            _app.EnBd(db => Aprobar(db, email));
        return await _app.ClienteAutenticadoAsync(email, Clave);
    }

    private static void Aprobar(ApplicationDbContext db, string email)
    {
        var empresa = db.UsuariosEmpresa.Where(m => m.Usuario.Email == email).Select(m => m.Empresa).Single();
        empresa.EstadoValidacion = "Aprobada";
        db.SaveChanges();
    }

    /// <summary>Lee el cuerpo como JSON; se puede llamar varias veces sobre la misma respuesta.</summary>
    private static async Task<JsonElement> Json(HttpResponseMessage r)
    {
        await r.Content.LoadIntoBufferAsync();
        return await r.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<string[]> Codigos(HttpResponseMessage r)
    {
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return CodigosDe(await Json(r));
    }

    private static string[] CodigosDe(JsonElement pagina) =>
        pagina.GetProperty("resultados").EnumerateArray().Select(t => t.GetProperty("codigoTalento").GetString()!).ToArray();

    private static string Q(string valor) => Uri.EscapeDataString(valor);

    // ---------- Catálogo de competencias (T-03) ----------

    // Entrada: tres perfiles publicados y dos ocultos (pendiente y desactivado) con competencias propias.
    // Acción: GET /api/talentos/competencias como empresa aprobada.
    // Resultado: todas las competencias publicadas, sin repetir y ordenadas; nada de los perfiles ocultos.
    [Fact]
    public async Task Catalogo_de_competencias_lista_solo_perfiles_publicados()
    {
        _app.EnBd(db => DatosPrueba.CrearVecinoConPerfil(db, "pendiente@test.cl", "Programador", "Técnica", 1,
            "Cobol, excel", null, null, estado: "Pendiente"));
        // "redes" sin mayúscula en otro perfil publicado: no se repite en el catálogo.
        _app.EnBd(db => DatosPrueba.CrearVecinoConPerfil(db, "rene@test.cl", "Técnico de soporte", "Técnica", 3,
            "redes", null, null));
        var empresa = await EmpresaAsync();

        var respuesta = await empresa.GetAsync(Ruta + "/competencias");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var catalogo = (await Json(respuesta)).EnumerateArray().Select(c => c.GetString()!).ToArray();
        Assert.Equal(new[] { "C#", "Excel", "Redes", "SAP", "Soporte TI", "SQL Server" }, catalogo);
    }

    [Fact]
    public async Task Catalogo_de_competencias_exige_empresa_aprobada()
    {
        var vecina = await _app.ClienteAutenticadoAsync("ana@test.cl", Clave);
        var pendiente = await EmpresaAsync(aprobada: false);

        Assert.Equal(HttpStatusCode.Forbidden, (await vecina.GetAsync(Ruta + "/competencias")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await pendiente.GetAsync(Ruta + "/competencias")).StatusCode);
    }

    // ---------- Acceso ----------

    [Fact]
    public async Task Sin_token_responde_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.CreateClient().GetAsync(Ruta)).StatusCode);
    }

    [Fact]
    public async Task Vecino_no_puede_buscar_en_la_vitrina()
    {
        var vecina = await _app.ClienteAutenticadoAsync("ana@test.cl", Clave);

        Assert.Equal(HttpStatusCode.Forbidden, (await vecina.GetAsync(Ruta)).StatusCode);
    }

    [Fact]
    public async Task Empresa_pendiente_recibe_403_con_mensaje_claro()
    {
        var empresa = await EmpresaAsync(aprobada: false);

        var respuesta = await empresa.GetAsync(Ruta);

        Assert.Equal(HttpStatusCode.Forbidden, respuesta.StatusCode);
        Assert.Contains("aprobada por la OMIL", (await Json(respuesta)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Empresa_aprobada_con_token_previo_ya_puede_buscar()
    {
        var empresa = await EmpresaAsync(aprobada: false);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync(Ruta)).StatusCode);

        _app.EnBd(db => Aprobar(db, "admin@andes.cl"));   // la OMIL aprueba; el token sigue siendo el mismo

        Assert.Equal(HttpStatusCode.OK, (await empresa.GetAsync(Ruta)).StatusCode);
    }

    [Fact]
    public async Task Reclutador_de_empresa_aprobada_puede_buscar()
    {
        var admin = await EmpresaAsync();
        (await admin.PostAsJsonAsync("/api/empresas/me/usuarios",
            new { run = "11.111.111-1", nombreCompleto = "Rodrigo Reclutador", email = "rrhh@andes.cl", password = Clave, aceptaTratamientoDatos = true }))
            .EnsureSuccessStatusCode();
        var reclutador = await _app.ClienteAutenticadoAsync("rrhh@andes.cl", Clave);

        Assert.Equal(HttpStatusCode.OK, (await reclutador.GetAsync(Ruta)).StatusCode);
    }

    // ---------- Resultados y privacidad ----------

    [Fact]
    public async Task Sin_filtros_lista_vecinos_activos_por_experiencia()
    {
        var empresa = await EmpresaAsync();

        var respuesta = await empresa.GetAsync(Ruta);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var pagina = await Json(respuesta);
        Assert.Equal([_contadora, _analista, _tecnico], CodigosDe(pagina));
        Assert.Equal(3, pagina.GetProperty("totalResultados").GetInt32());
    }

    // Entrada: perfil con institución, empleador, descripción y curso. Acción: búsqueda en la vitrina.
    // Resultado: resumen sin PII, sin institución, sin empleador, sin descripción ni cursos (solo /cv-ciego).
    [Fact]
    public async Task Resultados_no_contienen_datos_personales_ni_renta_exacta()
    {
        var empresa = await EmpresaAsync();

        var texto = await (await empresa.GetAsync(Ruta)).Content.ReadAsStringAsync();

        foreach (var pii in new[] { "Ana Rojas", "Tito", "Carla", "@test.cl", "usuarioId", "run", "950000", "600000", "email", "telefono",
                     "Instituto Reservado", "Empresa Reservada", "Implementación de servicios", "Curso de SQL avanzado" })
            Assert.DoesNotContain(pii, texto, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("portfolio.example.invalid", texto, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("$800.000 - $1.199.999", texto);   // solo el rango
        var primero = (await Json(await empresa.GetAsync(Ruta))).GetProperty("resultados")
            .EnumerateArray().Single(t => t.GetProperty("codigoTalento").GetString() == _analista);
        Assert.Equal(
            ["codigoTalento", "resumenLaboral", "carreraOcupacion", "nivelEducacional", "anosExperiencia", "competencias", "idiomas",
                "antecedentesEducacionales", "experienciasLaborales", "discapacidadLey21015", "rangoRenta"],
            primero.EnumerateObject().Select(p => p.Name));
        Assert.Equal("Desarrolladora con experiencia en servicios web",
            primero.GetProperty("resumenLaboral").GetString());
        Assert.Equal("Inglés", primero.GetProperty("idiomas")[0].GetProperty("nombre").GetString());
        Assert.Equal("Avanzado", primero.GetProperty("idiomas")[0].GetProperty("nivel").GetString());
        Assert.Equal("Analista programador",
            primero.GetProperty("antecedentesEducacionales")[0].GetProperty("carrera").GetString());
        Assert.Equal(2020,
            primero.GetProperty("antecedentesEducacionales")[0].GetProperty("anioEgreso").GetInt32());
        Assert.False(primero.GetProperty("antecedentesEducacionales")[0].TryGetProperty("institucion", out _));
        var experiencia = primero.GetProperty("experienciasLaborales")[0];
        Assert.Equal(["cargo", "anioInicio", "anioTermino", "actualmenteTrabajando"],
            experiencia.EnumerateObject().Select(p => p.Name));
        Assert.Equal("Desarrollador backend", experiencia.GetProperty("cargo").GetString());
        Assert.Equal(2021, experiencia.GetProperty("anioInicio").GetInt32());
        Assert.Null(primero.GetProperty("discapacidadLey21015").GetString());
    }

    // ---------- Detalle por código ----------

    // Entrada: código de un talento publicado. Acción: GET /api/talentos/{codigo}.
    // Resultado: 200 con el mismo resumen de la vitrina y exactamente una fila de auditoría.
    [Fact]
    public async Task Detalle_por_codigo_devuelve_el_resumen_y_audita_una_vez()
    {
        var empresa = await EmpresaAsync();

        var r = await empresa.GetAsync($"{Ruta}/{_analista.ToLowerInvariant()}");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var texto = await r.Content.ReadAsStringAsync();
        Assert.Contains("Desarrollador backend", texto);
        foreach (var oculto in new[] { "Ana Rojas", "@test.cl", "Instituto Reservado", "Empresa Reservada",
                     "Implementación de servicios", "Curso de SQL avanzado", "950000" })
            Assert.DoesNotContain(oculto, texto, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(_analista, (await Json(r)).GetProperty("codigoTalento").GetString());
        _app.EnBd(db => Assert.Equal(1, db.AuditoriaAccesoDatos.Count(a =>
            a.Accion == "BusquedaCiega" && a.RecursoId == _analista)));
    }

    // Entrada: código inexistente, de cuenta inactiva o de un vecino contratado. Acción: detalle.
    // Resultado: 404 (no se revela si el código existe fuera de la vitrina).
    [Fact]
    public async Task Detalle_de_talento_no_publicado_da_404()
    {
        _app.EnBd(db =>
        {
            db.PerfilesLaborales.Single(p => p.Usuario.Email == "carla@test.cl").FechaContratacionUtc = DateTime.UtcNow;
            db.SaveChanges();
        });
        var inactivo = "";
        _app.EnBd(db => inactivo = CodigoTalento.Formatear(
            db.PerfilesLaborales.Single(p => p.Usuario.Email == "inactivo@test.cl").Id));
        var empresa = await EmpresaAsync();

        foreach (var codigo in new[] { "TAL-999999", inactivo, _contadora })
            Assert.Equal(HttpStatusCode.NotFound, (await empresa.GetAsync($"{Ruta}/{codigo}")).StatusCode);
    }

    // Entrada: empresa pendiente de aprobación. Acción: detalle. Resultado: 403 y sin auditoría.
    [Fact]
    public async Task Detalle_exige_empresa_aprobada()
    {
        var empresa = await EmpresaAsync(aprobada: false);

        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync($"{Ruta}/{_analista}")).StatusCode);
        _app.EnBd(db => Assert.False(db.AuditoriaAccesoDatos.Any(a => a.RecursoId == _analista)));
    }

    [Fact]
    public async Task Revocar_consentimiento_general_oculta_el_perfil_de_la_busqueda()
    {
        using var vecina = await _app.ClienteAutenticadoAsync("ana@test.cl", Clave);
        var revocacion = await vecina.PutAsJsonAsync(
            "/api/consentimientos/me/datos-personales", new { acepta = false });
        Assert.Equal(HttpStatusCode.OK, revocacion.StatusCode);

        var empresa = await EmpresaAsync();

        Assert.DoesNotContain(_analista, await Codigos(await empresa.GetAsync(Ruta)));
    }

    [Fact]
    public async Task Revocar_consentimiento_de_inclusion_elimina_el_filtro_sensible()
    {
        using var vecino = await _app.ClienteAutenticadoAsync("tito@test.cl", Clave);
        var revocacion = await vecino.PutAsJsonAsync(
            "/api/consentimientos/me/inclusion-laboral", new { acepta = false });
        Assert.Equal(HttpStatusCode.OK, revocacion.StatusCode);

        var empresa = await EmpresaAsync();

        Assert.Empty(await Codigos(await empresa.GetAsync($"{Ruta}?soloLey21015=true")));
    }

    // ---------- Filtros ----------

    [Fact]
    public async Task Filtra_por_carrera_y_nivel()
    {
        var empresa = await EmpresaAsync();

        Assert.Equal([_analista], await Codigos(await empresa.GetAsync($"{Ruta}?carrera=Analista")));
        Assert.Equal([_contadora, _analista], await Codigos(await empresa.GetAsync($"{Ruta}?nivelEducacional=Universitaria")));
    }

    [Fact]
    public async Task Varias_competencias_deben_cumplirse_todas()
    {
        var empresa = await EmpresaAsync();

        Assert.Equal([_analista], await Codigos(await empresa.GetAsync($"{Ruta}?competencias={Q("C#")}&competencias=SQL")));
        Assert.Empty(await Codigos(await empresa.GetAsync($"{Ruta}?competencias=SQL&competencias=Redes")));
    }

    [Fact]
    public async Task Filtra_por_idioma_experiencia_y_ley_21015()
    {
        var empresa = await EmpresaAsync();

        Assert.Equal([_analista, _tecnico], await Codigos(await empresa.GetAsync($"{Ruta}?idiomas={Q("Inglés")}")));
        Assert.Equal([_contadora, _analista], await Codigos(await empresa.GetAsync($"{Ruta}?anosExperienciaMinimo=5")));
        Assert.Equal([_tecnico], await Codigos(await empresa.GetAsync($"{Ruta}?soloLey21015=true")));
    }

    [Fact]
    public async Task Renta_maxima_usa_rangos_e_incluye_no_informada_por_defecto()
    {
        var empresa = await EmpresaAsync();

        // $700.000 cubre los rangos "Menos de $500.000" y "$500.000 - $799.999"
        Assert.Equal([_contadora, _tecnico], await Codigos(await empresa.GetAsync($"{Ruta}?rentaMaxima=700000")));
        Assert.Equal([_tecnico], await Codigos(await empresa.GetAsync($"{Ruta}?rentaMaxima=700000&incluirRentaNoInformada=false")));
    }

    [Fact]
    public async Task Filtros_combinados()
    {
        var empresa = await EmpresaAsync();

        var respuesta = await empresa.GetAsync($"{Ruta}?nivelEducacional=Universitaria&idiomas={Q("Inglés")}&rentaMaxima=1000000");

        Assert.Equal([_analista], await Codigos(respuesta));
    }

    // ---------- Paginación y validación ----------

    [Fact]
    public async Task Pagina_los_resultados()
    {
        var empresa = await EmpresaAsync();

        var respuesta = await empresa.GetAsync($"{Ruta}?tamanoPagina=2&pagina=2");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var pagina = await Json(respuesta);
        Assert.Equal([_tecnico], CodigosDe(pagina));
        Assert.Equal(2, pagina.GetProperty("pagina").GetInt32());
        Assert.Equal(3, pagina.GetProperty("totalResultados").GetInt32());
        Assert.Equal(2, pagina.GetProperty("totalPaginas").GetInt32());
    }

    [Theory]
    [InlineData("tamanoPagina=51")]
    [InlineData("pagina=0")]
    [InlineData("nivelEducacional=Doctorado")]
    [InlineData("anosExperienciaMinimo=-1")]
    [InlineData("rentaMaxima=-5")]
    public async Task Filtros_invalidos_responden_400(string query)
    {
        var empresa = await EmpresaAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await empresa.GetAsync($"{Ruta}?{query}")).StatusCode);
    }
}
