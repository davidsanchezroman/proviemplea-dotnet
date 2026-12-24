using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

public sealed class AntecedentesApiTests : IDisposable
{
    private const string Perfil = "/api/vecinos/me/perfil";
    private const string Clave = "Clave2026!";
    private readonly ApiFactory _app = new();

    public void Dispose() => _app.Dispose();

    private async Task<HttpClient> VecinoAsync(string correo)
    {
        _app.CrearUsuario(correo, Clave);
        var cliente = await _app.ClienteAutenticadoAsync(correo, Clave);
        var perfil = await cliente.PutAsJsonAsync(Perfil, new
        {
            carreraOcupacion = "Analista programador",
            nivelEducacional = "Universitaria",
            anosExperiencia = 4,
            pretensionRenta = 950000,
            competencias = Array.Empty<string>(),
            idiomas = Array.Empty<object>(),
            discapacidadLey21015 = false,
        });
        perfil.EnsureSuccessStatusCode();
        return cliente;
    }

    [Fact]
    public async Task Vecino_puede_agregar_listar_actualizar_y_eliminar_varios_antecedentes()
    {
        var cliente = await VecinoAsync("historial@test.cl");
        var estudio1 = await cliente.PostAsJsonAsync($"{Perfil}/estudios", new
        {
            titulo = "Analista programador",
            nivelEducacional = "Técnica",
            institucion = "Instituto Privado",
            fechaInicio = "2018-03-01",
            fechaTermino = "2020-12-01",
            enCurso = false,
        });
        var estudio2 = await cliente.PostAsJsonAsync($"{Perfil}/estudios", new
        {
            titulo = "Ingeniería informática",
            nivelEducacional = "Universitaria",
            institucion = "Universidad Privada",
            fechaInicio = "2022-03-01",
            fechaTermino = (DateOnly?)null,
            enCurso = true,
        });
        var trabajo1 = await cliente.PostAsJsonAsync($"{Perfil}/experiencias", new
        {
            cargo = "Desarrolladora backend",
            empresa = "Empresa Reservada A",
            descripcion = "Implementación de servicios API",
            fechaInicio = "2021-01-01",
            fechaTermino = "2023-12-01",
            actualmenteTrabajando = false,
        });
        var trabajo2 = await cliente.PostAsJsonAsync($"{Perfil}/experiencias", new
        {
            cargo = "Analista de sistemas",
            empresa = "Empresa Reservada B",
            descripcion = (string?)null,
            fechaInicio = "2024-01-01",
            fechaTermino = (DateOnly?)null,
            actualmenteTrabajando = true,
        });

        Assert.Equal(HttpStatusCode.Created, estudio1.StatusCode);
        Assert.Equal(HttpStatusCode.Created, estudio2.StatusCode);
        Assert.Equal(HttpStatusCode.Created, trabajo1.StatusCode);
        Assert.Equal(HttpStatusCode.Created, trabajo2.StatusCode);

        var estudios = await (await cliente.GetAsync($"{Perfil}/estudios")).Content.ReadFromJsonAsync<JsonElement>();
        var experiencias = await (await cliente.GetAsync($"{Perfil}/experiencias")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, estudios.GetArrayLength());
        Assert.Equal("Universidad Privada", estudios[0].GetProperty("institucion").GetString());
        Assert.Equal(2, experiencias.GetArrayLength());
        Assert.Equal("Empresa Reservada B", experiencias[0].GetProperty("empresa").GetString());

        var estudio1Dto = await estudio1.Content.ReadFromJsonAsync<JsonElement>();
        var estudio2Dto = await estudio2.Content.ReadFromJsonAsync<JsonElement>();
        var estudioActualizado = await cliente.PutAsJsonAsync(
            $"{Perfil}/estudios/{estudio1Dto.GetProperty("id").GetInt32()}", new
            {
                titulo = "Analista programador actualizado",
                nivelEducacional = "Técnica",
                institucion = "Instituto Privado",
                fechaInicio = "2018-03-01",
                fechaTermino = "2020-12-01",
                enCurso = false,
            });
        Assert.Equal(HttpStatusCode.OK, estudioActualizado.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await cliente.DeleteAsync($"{Perfil}/estudios/{estudio2Dto.GetProperty("id").GetInt32()}")).StatusCode);

        var experiencia1 = await trabajo1.Content.ReadFromJsonAsync<JsonElement>();
        var actualizada = await cliente.PutAsJsonAsync($"{Perfil}/experiencias/{experiencia1.GetProperty("id").GetInt32()}", new
        {
            cargo = "Desarrolladora de software",
            empresa = "Empresa Reservada A",
            descripcion = "Diseño y mantenimiento de servicios API",
            fechaInicio = "2021-01-01",
            fechaTermino = "2023-12-01",
            actualmenteTrabajando = false,
        });
        Assert.Equal(HttpStatusCode.OK, actualizada.StatusCode);

        var trabajo2Dto = await trabajo2.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.NoContent,
            (await cliente.DeleteAsync($"{Perfil}/experiencias/{trabajo2Dto.GetProperty("id").GetInt32()}")).StatusCode);
        Assert.Equal(1, (await (await cliente.GetAsync($"{Perfil}/experiencias")).Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());
        var estudiosFinales = await (await cliente.GetAsync($"{Perfil}/estudios")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, estudiosFinales.GetArrayLength());
        Assert.Equal("Analista programador actualizado", estudiosFinales[0].GetProperty("titulo").GetString());
        _app.EnBd(db =>
        {
            var usuarioId = db.Usuarios.Single(u => u.Email == "historial@test.cl").Id;
            Assert.Contains(db.AuditoriaAccesoDatos, a =>
                a.ActorUsuarioId == usuarioId && a.Accion == "Creacion" && a.Recurso == "Estudio");
            Assert.Contains(db.AuditoriaAccesoDatos, a =>
                a.ActorUsuarioId == usuarioId && a.Accion == "Rectificacion" && a.Recurso == "Experiencia");
            Assert.Contains(db.AuditoriaAccesoDatos, a =>
                a.ActorUsuarioId == usuarioId && a.Accion == "Eliminacion" && a.Recurso == "Experiencia");
        });
    }

    [Fact]
    public async Task No_puede_editar_antecedentes_de_otro_vecino()
    {
        var ana = await VecinoAsync("ana.historial@test.cl");
        var luis = await VecinoAsync("luis.historial@test.cl");
        var creado = await ana.PostAsJsonAsync($"{Perfil}/estudios", new
        {
            titulo = "Técnico en informática",
            nivelEducacional = "Técnica",
            institucion = "Instituto Reservado",
            fechaInicio = "2018-03-01",
            fechaTermino = "2020-12-01",
            enCurso = false,
        });
        var estudio = await creado.Content.ReadFromJsonAsync<JsonElement>();

        var respuesta = await luis.DeleteAsync($"{Perfil}/estudios/{estudio.GetProperty("id").GetInt32()}");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        var deAna = await (await ana.GetAsync($"{Perfil}/estudios")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Single(deAna.EnumerateArray());
    }

    [Fact]
    public async Task No_permite_exponer_datos_personales_en_cargo_o_descripcion()
    {
        var cliente = await VecinoAsync("pii.historial@test.cl");

        var respuesta = await cliente.PostAsJsonAsync($"{Perfil}/experiencias", new
        {
            cargo = "Analista programador",
            empresa = "Empresa Reservada",
            descripcion = "Contactar a maria@correo.invalid",
            fechaInicio = "2021-01-01",
            fechaTermino = (DateOnly?)null,
            actualmenteTrabajando = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var error = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(error.GetProperty("errors").TryGetProperty("Descripcion", out _));
    }

    [Fact]
    public async Task Empresa_de_experiencia_con_datos_personales_se_rechaza()
    {
        var cliente = await VecinoAsync("empresa-pii.historial@test.cl");

        var respuesta = await cliente.PostAsJsonAsync($"{Perfil}/experiencias", new
        {
            cargo = "Analista programador",
            empresa = "María José Pérez",
            descripcion = "Análisis de sistemas",
            fechaInicio = "2021-01-01",
            fechaTermino = (DateOnly?)null,
            actualmenteTrabajando = true,
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        var error = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(error.GetProperty("errors").TryGetProperty("Empresa", out _));
    }

    [Fact]
    public async Task Rechaza_periodos_con_fecha_de_termino_anterior_al_inicio()
    {
        var cliente = await VecinoAsync("fechas.historial@test.cl");

        var respuesta = await cliente.PostAsJsonAsync($"{Perfil}/estudios", new
        {
            titulo = "Analista programador",
            nivelEducacional = "Técnica",
            institucion = "Instituto",
            fechaInicio = "2022-03-01",
            fechaTermino = "2020-12-01",
            enCurso = false,
        });

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Vecino_puede_administrar_cursos_complementarios_del_cv()
    {
        var cliente = await VecinoAsync("cursos.historial@test.cl");
        var creado = await cliente.PostAsJsonAsync($"{Perfil}/cursos", new
        {
            nombre = "Excel avanzado",
            anioObtencion = 2024,
        });

        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var curso = await creado.Content.ReadFromJsonAsync<JsonElement>();
        var id = curso.GetProperty("id").GetInt32();
        Assert.Equal("Excel avanzado", curso.GetProperty("nombre").GetString());
        Assert.Equal(2024, curso.GetProperty("anioObtencion").GetInt32());

        var cursos = await cliente.GetFromJsonAsync<JsonElement>($"{Perfil}/cursos");
        Assert.Single(cursos.EnumerateArray());
        var actualizacion = await cliente.PutAsJsonAsync($"{Perfil}/cursos/{id}", new
        {
            nombre = "Excel para análisis de datos",
            anioObtencion = 2025,
        });
        Assert.Equal(HttpStatusCode.OK, actualizacion.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await cliente.DeleteAsync($"{Perfil}/cursos/{id}")).StatusCode);
        _app.EnBd(db => Assert.Contains(db.AuditoriaAccesoDatos,
            a => a.Recurso == "CursoComplementario" && a.Accion == "Creacion"));
    }

    [Fact]
    public async Task Curso_con_anio_fuera_de_rango_o_datos_personales_se_rechaza()
    {
        var cliente = await VecinoAsync("curso-pii.historial@test.cl");

        var anioInvalido = await cliente.PostAsJsonAsync($"{Perfil}/cursos", new
        {
            nombre = "Excel avanzado",
            anioObtencion = 1800,
        });
        var nombrePersonal = await cliente.PostAsJsonAsync($"{Perfil}/cursos", new
        {
            nombre = "Curso de María José",
            anioObtencion = 2024,
        });

        Assert.Equal(HttpStatusCode.BadRequest, anioInvalido.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, nombrePersonal.StatusCode);
        _app.EnBd(db => Assert.Empty(db.CursosComplementarios));
    }

    /// <summary>
    /// Entrada: curso de la vecina A. Acción: la vecina B intenta editarlo y eliminarlo.
    /// Resultado: 404 en ambos casos y el curso queda intacto (el id sale del token, no de la URL).
    /// </summary>
    [Fact]
    public async Task No_puede_editar_ni_eliminar_cursos_de_otro_vecino()
    {
        var duena = await VecinoAsync("curso-duena.historial@test.cl");
        var otra = await VecinoAsync("curso-otra.historial@test.cl");
        var creado = await duena.PostAsJsonAsync($"{Perfil}/cursos", new { nombre = "Excel avanzado", anioObtencion = 2024 });
        var id = (await creado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var edicion = await otra.PutAsJsonAsync($"{Perfil}/cursos/{id}", new { nombre = "Curso ajeno", anioObtencion = 2023 });
        var borrado = await otra.DeleteAsync($"{Perfil}/cursos/{id}");

        Assert.Equal(HttpStatusCode.NotFound, edicion.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, borrado.StatusCode);
        _app.EnBd(db => Assert.Equal("Excel avanzado", Assert.Single(db.CursosComplementarios).Nombre));
    }

    /// <summary>
    /// Entrada: curso válido. Acción: editarlo con un correo en el nombre.
    /// Resultado: 400 en el campo Nombre y el nombre anterior se conserva.
    /// </summary>
    [Fact]
    public async Task Editar_curso_con_datos_personales_se_rechaza()
    {
        var cliente = await VecinoAsync("curso-edicion.historial@test.cl");
        var creado = await cliente.PostAsJsonAsync($"{Perfil}/cursos", new { nombre = "Excel avanzado", anioObtencion = 2024 });
        var id = (await creado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();

        var edicion = await cliente.PutAsJsonAsync($"{Perfil}/cursos/{id}",
            new { nombre = "Curso dictado por contacto@correo.cl", anioObtencion = 2024 });

        Assert.Equal(HttpStatusCode.BadRequest, edicion.StatusCode);
        Assert.Contains("Nombre", await edicion.Content.ReadAsStringAsync());
        _app.EnBd(db => Assert.Equal("Excel avanzado", Assert.Single(db.CursosComplementarios).Nombre));
    }
}
