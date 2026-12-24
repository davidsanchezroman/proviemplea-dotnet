using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>GET/PUT /api/vecinos/me/perfil: CV ciego del vecino autenticado (PB_09, RF_02).</summary>
public sealed class PerfilApiTests : IDisposable
{
    private const string Ruta = "/api/vecinos/me/perfil";
    private const string Clave = "Clave2026!";

    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    private static object Perfil(
        string carrera = "Analista programador", string nivel = "Universitaria",
        string[]? competencias = null, object[]? idiomas = null, decimal? renta = 950000,
        string? resumen = "Experiencia en desarrollo de sistemas") => new
    {
        carreraOcupacion = carrera,
        resumenLaboral = resumen,
        nivelEducacional = nivel,
        anosExperiencia = 4,
        pretensionRenta = renta,
        competencias = competencias ?? ["C#", "SQL Server", "c#", "  Scrum  "],
        idiomas = idiomas ?? [new { nombre = "Inglés", nivel = "Intermedio" }],
        discapacidadLey21015 = false,
    };

    private async Task<HttpClient> VecinoAsync(string email = "vecina@test.cl")
    {
        _app.CrearUsuario(email, Clave);
        return await _app.ClienteAutenticadoAsync(email, Clave);
    }

    private static async Task<string[]> Errores(HttpResponseMessage r, string campo) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").GetProperty(campo)
            .EnumerateArray().Select(e => e.GetString()!).ToArray();

    [Fact]
    public async Task Sin_token_responde_401()
    {
        var cliente = _app.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.PutAsJsonAsync(Ruta, Perfil())).StatusCode);
    }

    [Theory]
    [InlineData("Empresa")]
    [InlineData("AdminOMIL")]
    public async Task Usuario_que_no_es_vecino_responde_403(string tipo)
    {
        _app.CrearUsuario("otro@test.cl", Clave, tipo: tipo);
        var cliente = await _app.ClienteAutenticadoAsync("otro@test.cl", Clave);

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PutAsJsonAsync(Ruta, Perfil())).StatusCode);
    }

    [Fact]
    public async Task Vecino_sin_perfil_recibe_404()
    {
        var cliente = await VecinoAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await cliente.GetAsync(Ruta)).StatusCode);
    }

    [Fact]
    public async Task Vecino_pendiente_crea_su_perfil_y_lo_consulta()
    {
        var cliente = await VecinoAsync();

        var creado = await cliente.PutAsJsonAsync(Ruta, Perfil());
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);

        var perfil = await (await cliente.GetAsync(Ruta)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Matches("^TAL-\\d{6}$", perfil.GetProperty("codigoTalento").GetString());
        Assert.Equal("Analista programador", perfil.GetProperty("carreraOcupacion").GetString());
        Assert.Equal("Experiencia en desarrollo de sistemas", perfil.GetProperty("resumenLaboral").GetString());
        // Recorta espacios y quita duplicados sin distinguir mayúsculas ("C#" y "c#").
        Assert.Equal(["C#", "SQL Server", "Scrum"],
            perfil.GetProperty("competencias").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal(("Inglés", "Intermedio"), (
            perfil.GetProperty("idiomas")[0].GetProperty("nombre").GetString(),
            perfil.GetProperty("idiomas")[0].GetProperty("nivel").GetString()));
    }

    [Fact]
    public async Task Segundo_PUT_actualiza_el_mismo_perfil()
    {
        var cliente = await VecinoAsync();
        var primero = await (await cliente.PutAsJsonAsync(Ruta, Perfil())).Content.ReadFromJsonAsync<JsonElement>();

        var segundo = await cliente.PutAsJsonAsync(Ruta, Perfil(carrera: "Jefe de proyectos", competencias: ["Liderazgo"]));

        Assert.Equal(HttpStatusCode.OK, segundo.StatusCode);
        var actualizado = await segundo.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(primero.GetProperty("codigoTalento").GetString(), actualizado.GetProperty("codigoTalento").GetString());
        Assert.Equal("Jefe de proyectos", actualizado.GetProperty("carreraOcupacion").GetString());
        Assert.Equal(["Liderazgo"], actualizado.GetProperty("competencias").EnumerateArray().Select(c => c.GetString()));
        _app.EnBd(db => Assert.Single(db.PerfilesLaborales));
    }

    [Fact]
    public async Task Cada_vecino_solo_ve_su_propio_perfil()
    {
        var ana = await VecinoAsync("ana@test.cl");
        var luis = await VecinoAsync("luis@test.cl");
        await ana.PutAsJsonAsync(Ruta, Perfil(carrera: "Contadora"));

        Assert.Equal(HttpStatusCode.NotFound, (await luis.GetAsync(Ruta)).StatusCode);
        await luis.PutAsJsonAsync(Ruta, Perfil(carrera: "Electricista"));

        var perfilAna = await (await ana.GetAsync(Ruta)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Contadora", perfilAna.GetProperty("carreraOcupacion").GetString());
    }

    [Theory]
    [InlineData("contacto maria@correo.cl")]
    [InlineData("+56 9 1234 5678")]
    [InlineData("12.345.678-5")]
    [InlineData("https://linkedin.com/in/maria")]
    [InlineData("Excel por María José")]  // nombre del propio vecino
    public async Task Competencia_con_datos_personales_se_rechaza(string competencia)
    {
        var cliente = await VecinoAsync();

        var respuesta = await cliente.PutAsJsonAsync(Ruta, Perfil(competencias: ["C#", competencia]));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var errores = await Errores(respuesta, "Competencias");
        Assert.Contains(errores, e => e.Contains("datos personales"));
        Assert.DoesNotContain(errores, e => e.Contains(competencia)); // no repite el dato en el error
        _app.EnBd(db => Assert.Empty(db.PerfilesLaborales));
    }

    [Fact]
    public async Task Idioma_con_telefono_se_rechaza()
    {
        var cliente = await VecinoAsync();

        var respuesta = await cliente.PutAsJsonAsync(Ruta, Perfil(idiomas:
            [new { nombre = "Inglés", nivel = "Llamar al 912345678" }]));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("Idiomas", (await respuesta.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("errors").EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Resumen_laboral_con_datos_personales_se_rechaza()
    {
        var cliente = await VecinoAsync();

        var respuesta = await cliente.PutAsJsonAsync(
            Ruta, Perfil(resumen: "Contactar a maria@correo.invalid"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.NotEmpty(await Errores(respuesta, "ResumenLaboral"));
        _app.EnBd(db => Assert.Empty(db.PerfilesLaborales));
    }

    [Fact]
    public async Task Portafolio_heredado_no_se_expone_ni_se_borra_al_editar()
    {
        var cliente = await VecinoAsync();

        Assert.Equal(HttpStatusCode.Created, (await cliente.PutAsJsonAsync(Ruta, Perfil())).StatusCode);
        _app.EnBd(db =>
        {
            db.PerfilesLaborales.Single().PortafolioUrl = "https://portfolio.example.invalid/proyectos";
            db.SaveChanges();
        });

        var actualizado = await cliente.PutAsJsonAsync(Ruta, Perfil(carrera: "Analista de datos"));
        Assert.Equal(HttpStatusCode.OK, actualizado.StatusCode);
        Assert.False((await actualizado.Content.ReadFromJsonAsync<JsonElement>())
            .TryGetProperty("portafolioUrl", out _));
        _app.EnBd(db => Assert.Equal(
            "https://portfolio.example.invalid/proyectos",
            db.PerfilesLaborales.Single().PortafolioUrl));
    }

    [Fact]
    public async Task Nivel_educacional_fuera_de_la_lista_se_rechaza()
    {
        var cliente = await VecinoAsync();

        var respuesta = await cliente.PutAsJsonAsync(Ruta, Perfil(nivel: "Doctorado honoris causa"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.NotEmpty(await Errores(respuesta, "NivelEducacional"));
    }

    [Fact]
    public async Task Mas_de_30_competencias_o_items_muy_largos_se_rechazan()
    {
        var cliente = await VecinoAsync();

        var muchas = await cliente.PutAsJsonAsync(Ruta, Perfil(competencias: Enumerable.Range(1, 31).Select(i => $"Skill {i}").ToArray()));
        var larga = await cliente.PutAsJsonAsync(Ruta, Perfil(competencias: [new string('x', 51)]));

        Assert.Equal(HttpStatusCode.BadRequest, muchas.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, larga.StatusCode);
    }

    [Fact]
    public async Task Renta_negativa_se_rechaza()
    {
        var cliente = await VecinoAsync();

        var respuesta = await cliente.PutAsJsonAsync(Ruta, Perfil(renta: -1));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.NotEmpty(await Errores(respuesta, "PretensionRenta"));
    }

    [Fact]
    public async Task Cuenta_desactivada_con_token_vigente_no_puede_editar()
    {
        var cliente = await VecinoAsync();
        _app.EnBd(db =>
        {
            db.Usuarios.Single().Activo = false;
            db.SaveChanges();
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.PutAsJsonAsync(Ruta, Perfil())).StatusCode);   // token sin efecto (PB_20 A6)
    }

    // --- Disponibilidad (PB_16, RF_08): el vecino contratado vuelve a publicarse ---

    private const string RutaDisponibilidad = Ruta + "/disponibilidad";
    private static readonly DateTimeOffset Contratacion = new(2026, 11, 20, 15, 0, 0, TimeSpan.Zero);

    /// <summary>Vecina con perfil marcada como contratada por la OMIL.</summary>
    private async Task<HttpClient> VecinaContratadaAsync()
    {
        var cliente = await VecinoAsync();
        Assert.Equal(HttpStatusCode.Created, (await cliente.PutAsJsonAsync(Ruta, Perfil())).StatusCode);
        _app.EnBd(db =>
        {
            db.PerfilesLaborales.Single(p => p.Usuario.Email == "vecina@test.cl").FechaContratacionUtc = Contratacion;
            db.SaveChanges();
        });
        return cliente;
    }

    private DateTimeOffset? FechaContratacionEnBd()
    {
        DateTimeOffset? fecha = null;
        _app.EnBd(db => fecha = db.PerfilesLaborales.Single(p => p.Usuario.Email == "vecina@test.cl").FechaContratacionUtc);
        return fecha;
    }

    [Fact]
    public async Task Perfil_nuevo_se_informa_disponible()
    {
        var cliente = await VecinoAsync();
        await cliente.PutAsJsonAsync(Ruta, Perfil());

        var perfil = await (await cliente.GetAsync(Ruta)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(perfil.GetProperty("disponible").GetBoolean());
        Assert.Equal(JsonValueKind.Null, perfil.GetProperty("fechaContratacionUtc").ValueKind);
    }

    [Fact]
    public async Task Perfil_contratado_se_informa_no_disponible_con_su_fecha()
    {
        using var cliente = await VecinaContratadaAsync();

        var perfil = await (await cliente.GetAsync(Ruta)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.False(perfil.GetProperty("disponible").GetBoolean());
        Assert.Equal(Contratacion, perfil.GetProperty("fechaContratacionUtc").GetDateTimeOffset());
    }

    [Fact]
    public async Task Vecino_contratado_vuelve_a_publicarse()
    {
        using var cliente = await VecinaContratadaAsync();

        var respuesta = await cliente.PatchAsJsonAsync(RutaDisponibilidad, new { disponible = true });

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(cuerpo.GetProperty("disponible").GetBoolean());
        Assert.Null(FechaContratacionEnBd());
        var perfil = await (await cliente.GetAsync(Ruta)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(perfil.GetProperty("disponible").GetBoolean());
        // Queda constancia de que el vecino dejó sin efecto la contratación registrada por la OMIL.
        _app.EnBd(db => Assert.Contains(db.AuditoriaAccesoDatos, a =>
            a.Accion == "Modificacion" && a.Recurso == "Perfil" && a.ActorRol == "Vecino"));
    }

    [Fact]
    public async Task Volver_a_publicarse_es_idempotente()
    {
        var cliente = await VecinoAsync();
        await cliente.PutAsJsonAsync(Ruta, Perfil());

        var primera = await cliente.PatchAsJsonAsync(RutaDisponibilidad, new { disponible = true });
        var segunda = await cliente.PatchAsJsonAsync(RutaDisponibilidad, new { disponible = true });

        Assert.Equal(HttpStatusCode.OK, primera.StatusCode);
        Assert.Equal(HttpStatusCode.OK, segunda.StatusCode);
        Assert.Null(FechaContratacionEnBd());
    }

    [Fact]
    public async Task Vecino_no_puede_marcarse_no_disponible()
    {
        var cliente = await VecinoAsync();
        await cliente.PutAsJsonAsync(Ruta, Perfil());

        var respuesta = await cliente.PatchAsJsonAsync(RutaDisponibilidad, new { disponible = false });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("OMIL", (await Errores(respuesta, "Disponible"))[0]);
        Assert.Null(FechaContratacionEnBd());
    }

    [Fact]
    public async Task Disponibilidad_sin_valor_responde_400()
    {
        using var cliente = await VecinaContratadaAsync();

        var respuesta = await cliente.PatchAsJsonAsync(RutaDisponibilidad, new { });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Equal(Contratacion, FechaContratacionEnBd());
    }

    [Fact]
    public async Task Disponibilidad_sin_perfil_responde_404()
    {
        var cliente = await VecinoAsync();

        var respuesta = await cliente.PatchAsJsonAsync(RutaDisponibilidad, new { disponible = true });

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
    }

    [Fact]
    public async Task Disponibilidad_exige_ser_vecino()
    {
        _app.CrearUsuario("empresa@test.cl", Clave, tipo: "Empresa");
        var empresa = await _app.ClienteAutenticadoAsync("empresa@test.cl", Clave);
        var anonimo = _app.CreateClient();

        Assert.Equal(HttpStatusCode.Forbidden,
            (await empresa.PatchAsJsonAsync(RutaDisponibilidad, new { disponible = true })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonimo.PatchAsJsonAsync(RutaDisponibilidad, new { disponible = true })).StatusCode);
    }

    [Fact]
    public async Task Cuenta_desactivada_no_puede_volver_a_publicarse()
    {
        using var cliente = await VecinaContratadaAsync();
        _app.EnBd(db =>
        {
            db.Usuarios.Single(u => u.Email == "vecina@test.cl").Activo = false;
            db.SaveChanges();
        });

        var respuesta = await cliente.PatchAsJsonAsync(RutaDisponibilidad, new { disponible = true });

        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);   // token sin efecto (PB_20 A6)
        Assert.Equal(Contratacion, FechaContratacionEnBd());
    }
}
