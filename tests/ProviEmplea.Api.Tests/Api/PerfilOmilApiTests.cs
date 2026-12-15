using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Models;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// /api/admin/vecinos/{id}/perfil (T-06): la OMIL edita el CV en una atención presencial. Entrada: vecino
/// aprobado con perfil. Acción: crear, corregir y eliminar antecedentes. Resultado: las mismas reglas que
/// aplica el vecino, con el ejecutivo como autor en la auditoría.
/// </summary>
public sealed class PerfilOmilApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string EmailAdmin = "admin@omil.perfil.invalid";
    private const string EmailVecino = "vecino@perfilomil.invalid";
    private const string EmailOtro = "otro@perfilomil.invalid";
    private const string EmailSinPerfil = "sinperfil@perfilomil.invalid";
    private const string EmailEmpresa = "empresa@perfilomil.invalid";
    private readonly ApiFactory _app = new();
    private int _adminId, _vecinoId, _otroId, _sinPerfilId, _usuarioEmpresaId;

    public PerfilOmilApiTests()
    {
        var rubro = _app.SembrarRubros();
        _app.EnBd(db =>
        {
            _adminId = DatosPrueba.CrearUsuario(db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada");
            DatosPrueba.CrearVecinoConPerfil(db, EmailVecino, "Cajero", "Media", 2, null, null, null);
            DatosPrueba.CrearVecinoConPerfil(db, EmailOtro, "Garzón", "Media", 3, null, null, null);
            _sinPerfilId = DatosPrueba.CrearUsuario(db, EmailSinPerfil, Clave, estado: "Aprobada");
            DatosPrueba.CrearEmpresa(db, rubro, EmailEmpresa, "PO-EMP-1", aprobada: true);
            _vecinoId = db.Usuarios.Single(u => u.Email == EmailVecino).Id;
            _otroId = db.Usuarios.Single(u => u.Email == EmailOtro).Id;
            _usuarioEmpresaId = db.Usuarios.Single(u => u.Email == EmailEmpresa).Id;
        });
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Edita_el_perfil_y_queda_el_ejecutivo_como_autor()
    {
        using var admin = await AdminAsync();
        var r = await admin.PutAsJsonAsync(Ruta(_vecinoId), Perfil("Vendedor"));
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);

        var leido = await admin.GetFromJsonAsync<JsonElement>(Ruta(_vecinoId));
        Assert.Equal("Vendedor", leido.GetProperty("carreraOcupacion").GetString());
        _app.EnBd(db =>
        {
            var perfilId = db.PerfilesLaborales.Single(p => p.UsuarioId == _vecinoId).Id;
            var a = db.AuditoriaAccesoDatos.Single(x => x.Accion == "Modificacion" && x.Recurso == "Perfil");
            Assert.Equal((_adminId, "AdminOMIL", $"{_vecinoId}/{perfilId}", "AtencionPresencialOMIL"),
                (a.ActorUsuarioId, a.ActorRol, a.RecursoId, a.Finalidad));
            Assert.Contains(db.AuditoriaAccesoDatos, x => x.Accion == "Consulta" && x.Recurso == "Perfil" && x.ActorUsuarioId == _adminId);
        });
    }

    [Fact]
    public async Task Crea_el_perfil_de_un_vecino_que_no_lo_tiene()
    {
        using var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Ruta(_sinPerfilId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsJsonAsync($"{Ruta(_sinPerfilId)}/cursos", Curso("Excel"))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await admin.PutAsJsonAsync(Ruta(_sinPerfilId), Perfil("Jardinero"))).StatusCode);
        _app.EnBd(db => Assert.Equal("Jardinero", db.PerfilesLaborales.Single(p => p.UsuarioId == _sinPerfilId).CarreraOcupacion));
    }

    [Theory]
    [InlineData("estudios")]
    [InlineData("experiencias")]
    [InlineData("cursos")]
    public async Task Crea_corrige_y_elimina_antecedentes_solo_del_vecino_indicado(string tipo)
    {
        object Cuerpo(string texto) => tipo switch
        {
            "estudios" => new { titulo = texto, nivelEducacional = "Técnica", institucion = "Instituto", fechaInicio = "2020-03-01", enCurso = true },
            "experiencias" => new { cargo = texto, empresa = "Comercial Sur", fechaInicio = "2020-03-01", actualmenteTrabajando = true },
            _ => Curso(texto),
        };
        using var admin = await AdminAsync();
        var ruta = $"{Ruta(_vecinoId)}/{tipo}";

        var creado = await admin.PostAsJsonAsync(ruta, Cuerpo("Bodega"));
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        var id = (await creado.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.OK, (await admin.PutAsJsonAsync($"{ruta}/{id}", Cuerpo("Logística"))).StatusCode);
        Assert.Contains("Log", await admin.GetStringAsync(ruta));

        // El id de un antecedente ajeno no sirve desde la ficha de otro vecino.
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"{Ruta(_otroId)}/{tipo}/{id}", Cuerpo("Ajeno"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"{Ruta(_otroId)}/{tipo}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"{ruta}/{id}")).StatusCode);
        Assert.Equal("[]", await admin.GetStringAsync(ruta));
        _app.EnBd(db =>
        {
            // Tras eliminarlo, la auditoría todavía indica de qué vecino era.
            var acciones = db.AuditoriaAccesoDatos.Where(a => a.RecursoId == $"{_vecinoId}/{id}" && a.ActorUsuarioId == _adminId
                && a.Finalidad == "AtencionPresencialOMIL").Select(a => a.Accion).ToList();
            Assert.Superset(new HashSet<string> { "Creacion", "Rectificacion", "Eliminacion" }, acciones.ToHashSet());
        });
    }

    [Fact]
    public async Task Aplica_las_mismas_reglas_que_al_vecino()
    {
        using var admin = await AdminAsync();
        // Datos de contacto en el CV ciego y marca Ley 21.015 sin su autorización.
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(Ruta(_vecinoId), Perfil("Llamar al +56 9 1234 5678"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync(Ruta(_vecinoId), Perfil("Vendedor", ley: true))).StatusCode);
        _app.EnBd(db => Assert.Equal("Cajero", db.PerfilesLaborales.Single(p => p.UsuarioId == _vecinoId).CarreraOcupacion));
    }

    [Fact]
    public async Task Vuelve_a_publicar_a_un_vecino_colocado()
    {
        _app.EnBd(db => { db.PerfilesLaborales.Single(p => p.UsuarioId == _vecinoId).FechaContratacionUtc = DateTimeOffset.UtcNow; db.SaveChanges(); });
        using var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"{Ruta(_vecinoId)}/disponibilidad", new { disponible = true })).StatusCode);
        _app.EnBd(db => Assert.Null(db.PerfilesLaborales.Single(p => p.UsuarioId == _vecinoId).FechaContratacionUtc));
    }

    [Fact]
    public async Task Sin_consentimiento_o_con_la_cuenta_desactivada_responde_403()
    {
        _app.EnBd(db =>
        {
            db.Consentimientos.Add(new Consentimiento
            {
                UsuarioId = _vecinoId, Tipo = TiposConsentimiento.DatosPersonales, Aceptado = false,
                VersionDocumento = "prueba", FechaUtc = DateTime.UtcNow.AddMinutes(1),
            });
            db.Usuarios.Single(u => u.Id == _otroId).Activo = false;
            db.SaveChanges();
        });
        using var admin = await AdminAsync();
        foreach (var id in new[] { _vecinoId, _otroId })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(Ruta(id))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync($"{Ruta(id)}/estudios")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync(Ruta(id), Perfil("Vendedor"))).StatusCode);
        }
        var ficha = await admin.GetFromJsonAsync<JsonElement>($"/api/admin/vecinos/{_vecinoId}");
        Assert.False(ficha.GetProperty("datosPersonalesAutorizados").GetBoolean());
    }

    [Fact]
    public async Task Solo_la_omil_accede_y_solo_a_vecinos()
    {
        using var admin = await AdminAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Ruta(_usuarioEmpresaId))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync(Ruta(99_999))).StatusCode);
        foreach (var email in new[] { EmailVecino, EmailEmpresa })
        {
            using var cliente = await _app.ClienteAutenticadoAsync(email, Clave);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(Ruta(_vecinoId))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PutAsJsonAsync(Ruta(_vecinoId), Perfil("X y Z"))).StatusCode);
        }
        using var anonimo = _app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Ruta(_vecinoId))).StatusCode);
    }

    private static string Ruta(int vecinoId) => $"/api/admin/vecinos/{vecinoId}/perfil";
    private static object Curso(string nombre) => new { nombre, anioObtencion = 2023 };
    private static object Perfil(string carrera, bool ley = false) => new
    {
        carreraOcupacion = carrera,
        nivelEducacional = "Media",
        anosExperiencia = 4,
        competencias = new[] { "Caja" },
        idiomas = Array.Empty<object>(),
        discapacidadLey21015 = ley,
    };

    private Task<HttpClient> AdminAsync() => _app.ClienteAutenticadoAsync(EmailAdmin, Clave);
}
