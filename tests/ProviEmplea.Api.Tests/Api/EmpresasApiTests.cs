using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>PB_10 / RF_03: registro de empresas, perfil corporativo y subusuarios de RR.HH.</summary>
public sealed class EmpresasApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string RutAndes = "76.123.456-0";
    private const string RutSur = "77.654.321-7";

    private readonly ApiFactory _app = new();
    private readonly HttpClient _anonimo;
    private readonly int _comunaId;
    private readonly int _rubroId;

    public EmpresasApiTests()
    {
        _anonimo = _app.CreateClient();
        _comunaId = _app.SembrarComunas();
        _rubroId = _app.SembrarRubros();
    }

    public void Dispose() => _app.Dispose();

    private object Registro(string email = "admin@andes.cl", string rut = RutAndes, string run = "12.345.678-5",
        int? rubro = null, string tipo = "Mediana", bool acepta = true) => new
    {
        run,
        nombreCompleto = "Ana Representante",
        email,
        password = Clave,
        rutEmpresa = rut,
        razonSocial = "Andes SpA",
        sectorIndustrialId = rubro ?? _rubroId,
        comunaId = _comunaId,
        tipoEmpresa = tipo,
        beneficios = "Horario flexible",
        aceptaTratamientoDatos = acepta,
    };

    private static object Reclutador(string email = "rrhh@andes.cl", string run = "11.111.111-1",
        bool acepta = true) => new
    {
        run,
        nombreCompleto = "Rodrigo Reclutador",
        email,
        password = Clave,
        aceptaTratamientoDatos = acepta,
    };

    private async Task<HttpClient> AdminAndesAsync()
    {
        (await _anonimo.PostAsJsonAsync("/api/empresas/registro", Registro())).EnsureSuccessStatusCode();
        return await _app.ClienteAutenticadoAsync("admin@andes.cl", Clave);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<string[]> Errores(HttpResponseMessage r, string campo) =>
        (await Json(r)).GetProperty("errors").GetProperty(campo).EnumerateArray().Select(e => e.GetString()!).ToArray();

    // ---------- Registro ----------

    [Fact]
    public async Task Registro_valido_crea_empresa_y_administrador_pendientes()
    {
        var respuesta = await _anonimo.PostAsJsonAsync("/api/empresas/registro", Registro(email: "Admin@Andes.CL"));

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        Assert.Equal("Pendiente", (await Json(respuesta)).GetProperty("estadoValidacion").GetString());

        _app.EnBd(db =>
        {
            var empresa = db.Empresas.Include(e => e.Miembros).ThenInclude(m => m.Usuario).Single();
            Assert.Equal("76123456-0", empresa.RutEmpresa);   // RUT normalizado
            Assert.Equal("andes.cl", empresa.DominioCorreo);
            Assert.Equal("Pendiente", empresa.EstadoValidacion);
            var admin = Assert.Single(empresa.Miembros);
            Assert.Equal("Administrador", admin.Rol);
            Assert.Equal("Empresa", admin.Usuario.TipoUsuario);
            Assert.Equal("admin@andes.cl", admin.Usuario.Email);
            Assert.NotEqual(Clave, admin.Usuario.PasswordHash);
            var consentimiento = Assert.Single(db.Consentimientos.Where(c => c.UsuarioId == admin.UsuarioId));
            Assert.True(consentimiento.Aceptado);
            Assert.Contains("MUESTRA", consentimiento.VersionDocumento);
        });
    }

    [Fact]
    public async Task Registro_sin_consentimiento_general_no_crea_empresa_ni_usuario()
    {
        var respuesta = await _anonimo.PostAsJsonAsync("/api/empresas/registro", Registro(acepta: false));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("AceptaTratamientoDatos", await respuesta.Content.ReadAsStringAsync());
        _app.EnBd(db =>
        {
            Assert.Empty(db.Empresas);
            Assert.Empty(db.Usuarios);
            Assert.Empty(db.Consentimientos);
        });
    }

    [Theory]
    [InlineData("andes@gmail.com")]
    [InlineData("andes@hotmail.cl")]
    [InlineData("andes@outlook.com")]
    public async Task Correo_no_corporativo_se_rechaza(string email)
    {
        var respuesta = await _anonimo.PostAsJsonAsync("/api/empresas/registro", Registro(email: email));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains(await Errores(respuesta, "Email"), e => e.Contains("correo corporativo"));
        _app.EnBd(db => Assert.Empty(db.Empresas));
    }

    [Fact]
    public async Task Rut_de_empresa_invalido_se_rechaza()
    {
        var respuesta = await _anonimo.PostAsJsonAsync("/api/empresas/registro", Registro(rut: "76.123.456-1"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("El RUT de la empresa no es válido.", await Errores(respuesta, "RutEmpresa"));
    }

    [Fact]
    public async Task Rubro_inexistente_o_tipo_invalido_se_rechazan()
    {
        var rubro = await _anonimo.PostAsJsonAsync("/api/empresas/registro", Registro(rubro: 9999));
        var tipo = await _anonimo.PostAsJsonAsync("/api/empresas/registro", Registro(tipo: "Gigante"));

        Assert.Equal(HttpStatusCode.BadRequest, rubro.StatusCode);
        Assert.NotEmpty(await Errores(rubro, "SectorIndustrialId"));
        Assert.Equal(HttpStatusCode.BadRequest, tipo.StatusCode);
        Assert.NotEmpty(await Errores(tipo, "TipoEmpresa"));
    }

    [Fact]
    public async Task Rut_de_empresa_repetido_responde_409()
    {
        await _anonimo.PostAsJsonAsync("/api/empresas/registro", Registro());

        var respuesta = await _anonimo.PostAsJsonAsync("/api/empresas/registro",
            Registro(email: "otro@andes.cl", run: "11.111.111-1", rut: "76123456-0"));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("RUT", (await Json(respuesta)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Correo_del_representante_repetido_responde_409_generico()
    {
        await _anonimo.PostAsJsonAsync("/api/empresas/registro", Registro());

        var respuesta = await _anonimo.PostAsJsonAsync("/api/empresas/registro",
            Registro(rut: RutSur, run: "11.111.111-1"));

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Equal("Ya existe una cuenta registrada con ese RUN o correo.", (await Json(respuesta)).GetProperty("detail").GetString());
    }

    // ---------- Perfil corporativo ----------

    [Fact]
    public async Task Administrador_ve_y_actualiza_el_perfil()
    {
        var admin = await AdminAndesAsync();

        var perfil = await Json(await admin.GetAsync("/api/empresas/me"));
        Assert.Equal("Andes SpA", perfil.GetProperty("razonSocial").GetString());
        Assert.Equal("Administrador", perfil.GetProperty("miRol").GetString());
        Assert.Equal("Tecnología", perfil.GetProperty("rubro").GetString());

        var actualizado = await admin.PutAsJsonAsync("/api/empresas/me",
            new { razonSocial = "Andes Tecnología SpA", sectorIndustrialId = _rubroId, tipoEmpresa = "Grande", beneficios = "Teletrabajo" });

        Assert.Equal(HttpStatusCode.OK, actualizado.StatusCode);
        var cuerpo = await Json(actualizado);
        Assert.Equal("Andes Tecnología SpA", cuerpo.GetProperty("razonSocial").GetString());
        Assert.Equal("Grande", cuerpo.GetProperty("tipoEmpresa").GetString());
        Assert.Equal("76123456-0", cuerpo.GetProperty("rutEmpresa").GetString()); // el RUT no cambia
    }

    // Entrada: administrador que edita el teléfono de contacto. Acción: PUT /api/empresas/me.
    // Resultado: se guarda en el representante (el que ve la OMIL); ausente no lo cambia, vacío lo borra,
    // un valor inválido da 400 y el reclutador no lo recibe.
    [Fact]
    public async Task Administrador_edita_el_telefono_de_contacto()
    {
        var admin = await AdminAndesAsync();
        await admin.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador());
        var reclutador = await _app.ClienteAutenticadoAsync("rrhh@andes.cl", Clave);
        Task<HttpResponseMessage> Editar(string? telefono) => admin.PutAsJsonAsync("/api/empresas/me",
            new { razonSocial = "Andes SpA", sectorIndustrialId = _rubroId, tipoEmpresa = "Mediana", telefono });
        string? EnBd()
        {
            string? valor = null;
            _app.EnBd(db => valor = db.Empresas.Select(e => e.Usuario.Telefono).Single());
            return valor;
        }

        var guardado = await Json(await Editar("+56 9 8765 4321"));
        Assert.Equal("+56 9 8765 4321", guardado.GetProperty("telefono").GetString());
        Assert.Equal("+56 9 8765 4321", EnBd());
        Assert.Equal(JsonValueKind.Null, (await Json(await reclutador.GetAsync("/api/empresas/me"))).GetProperty("telefono").ValueKind);

        Assert.Equal(HttpStatusCode.OK, (await Editar(null)).StatusCode);
        Assert.Equal("+56 9 8765 4321", EnBd());

        Assert.Equal(HttpStatusCode.BadRequest, (await Editar("llámame")).StatusCode);
        Assert.Equal("+56 9 8765 4321", EnBd());

        Assert.Equal(HttpStatusCode.OK, (await Editar("")).StatusCode);
        Assert.Null(EnBd());
    }

    // Entrada: administrador con reseña y modalidad. Acción: PUT /api/empresas/me.
    // Resultado: se guardan y TipoEmpresa sigue funcionando; una modalidad fuera del dominio da 400 (T-01).
    [Fact]
    public async Task Administrador_edita_resena_y_modalidad()
    {
        var admin = await AdminAndesAsync();

        var actualizado = await admin.PutAsJsonAsync("/api/empresas/me", new
        {
            razonSocial = "Andes SpA", sectorIndustrialId = _rubroId, tipoEmpresa = "Mediana",
            resenaEmpresa = "Servicios de ingeniería en Providencia.", modalidadContratacion = "EST",
        });
        var invalida = await admin.PutAsJsonAsync("/api/empresas/me", new
        {
            razonSocial = "Andes SpA", sectorIndustrialId = _rubroId, tipoEmpresa = "Mediana", modalidadContratacion = "Honorarios",
        });

        var cuerpo = await Json(actualizado);
        Assert.Equal("Servicios de ingeniería en Providencia.", cuerpo.GetProperty("resenaEmpresa").GetString());
        Assert.Equal("EST", cuerpo.GetProperty("modalidadContratacion").GetString());
        Assert.Equal("Mediana", cuerpo.GetProperty("tipoEmpresa").GetString());
        Assert.False(cuerpo.GetProperty("tieneLogo").GetBoolean());
        Assert.Equal(HttpStatusCode.BadRequest, invalida.StatusCode);
        // Derecho de acceso: la exportación del titular incluye los datos nuevos de la empresa.
        var exportacion = await Json(await admin.GetAsync("/api/usuarios/me/exportacion"));
        Assert.Equal("EST", exportacion.GetProperty("empresa").GetProperty("modalidadContratacion").GetString());
    }

    private static MultipartFormDataContent Logo(byte[] contenido, string tipo = "image/png")
    {
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new(tipo);
        return new MultipartFormDataContent { { archivo, "logo", "logo.png" } };
    }

    // Entrada: PNG válido, PDF disfrazado y PNG de más de 1 MB. Acción: PUT /api/empresas/me/logo.
    // Resultado: solo el PNG se acepta, el logo se descarga como imagen y el reclutador recibe 403 (T-01).
    [Fact]
    public async Task Logo_solo_imagen_de_hasta_1_MB_y_solo_administrador()
    {
        var admin = await AdminAndesAsync();
        await admin.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador());
        var reclutador = await _app.ClienteAutenticadoAsync("rrhh@andes.cl", Clave);
        var grande = new byte[1024 * 1024 + 1];
        Archivos.Png.CopyTo(grande, 0);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync("/api/empresas/me/logo")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/empresas/me/logo", Logo(Archivos.Pdf, "image/png"))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsync("/api/empresas/me/logo", Logo(grande))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reclutador.PutAsync("/api/empresas/me/logo", Logo(Archivos.Png))).StatusCode);

        var subido = await admin.PutAsync("/api/empresas/me/logo", Logo(Archivos.Png));

        Assert.Equal(HttpStatusCode.OK, subido.StatusCode);
        Assert.True((await Json(subido)).GetProperty("tieneLogo").GetBoolean());
        var descarga = await reclutador.GetAsync("/api/empresas/me/logo");
        Assert.Equal(HttpStatusCode.OK, descarga.StatusCode);
        Assert.Equal("image/png", descarga.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Archivos.Png, await descarga.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task Vecino_no_puede_acceder_a_endpoints_de_empresa()
    {
        _app.CrearUsuario("vecina@test.cl", Clave);
        var vecina = await _app.ClienteAutenticadoAsync("vecina@test.cl", Clave);

        Assert.Equal(HttpStatusCode.Forbidden, (await vecina.GetAsync("/api/empresas/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await vecina.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador())).StatusCode);
    }

    [Fact]
    public async Task Sin_token_responde_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _anonimo.GetAsync("/api/empresas/me")).StatusCode);
    }

    // ---------- Subusuarios ----------

    [Fact]
    public async Task Administrador_agrega_reclutador_que_puede_iniciar_sesion()
    {
        var admin = await AdminAndesAsync();

        var creado = await admin.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador());

        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);
        Assert.Equal("Reclutador", (await Json(creado)).GetProperty("rol").GetString());

        var reclutador = await _app.ClienteAutenticadoAsync("rrhh@andes.cl", Clave);
        var perfil = await Json(await reclutador.GetAsync("/api/empresas/me"));
        Assert.Equal("Andes SpA", perfil.GetProperty("razonSocial").GetString());
        Assert.Equal("Reclutador", perfil.GetProperty("miRol").GetString());

        var miembros = await Json(await admin.GetAsync("/api/empresas/me/usuarios"));
        Assert.Equal(2, miembros.GetArrayLength());
    }

    [Fact]
    public async Task Reclutador_sin_consentimiento_general_no_se_enrola()
    {
        var admin = await AdminAndesAsync();

        var respuesta = await admin.PostAsJsonAsync(
            "/api/empresas/me/usuarios", Reclutador(acepta: false));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        _app.EnBd(db =>
        {
            Assert.Single(db.UsuariosEmpresa);
            Assert.Single(db.Consentimientos);
        });
    }

    [Fact]
    public async Task Reclutador_con_otro_dominio_se_rechaza()
    {
        var admin = await AdminAndesAsync();

        var respuesta = await admin.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador(email: "rrhh@otraempresa.cl"));

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains(await Errores(respuesta, "Email"), e => e.Contains("@andes.cl"));
    }

    [Fact]
    public async Task Reclutador_no_puede_administrar_la_cuenta()
    {
        var admin = await AdminAndesAsync();
        await admin.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador());
        var reclutador = await _app.ClienteAutenticadoAsync("rrhh@andes.cl", Clave);

        var editar = await reclutador.PutAsJsonAsync("/api/empresas/me",
            new { razonSocial = "Hackeada", sectorIndustrialId = _rubroId, tipoEmpresa = "Micro" });
        var agregar = await reclutador.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador(email: "otro@andes.cl", run: "10.000.013-K"));

        Assert.Equal(HttpStatusCode.Forbidden, editar.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, agregar.StatusCode);
        _app.EnBd(db => Assert.Equal("Andes SpA", db.Empresas.Single().RazonSocial));
    }

    [Fact]
    public async Task Reclutador_desactivado_ya_no_puede_iniciar_sesion()
    {
        var admin = await AdminAndesAsync();
        var id = (await Json(await admin.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador()))).GetProperty("usuarioId").GetInt32();

        var respuesta = await admin.DeleteAsync($"/api/empresas/me/usuarios/{id}");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.False((await Json(respuesta)).GetProperty("activo").GetBoolean());
        var login = await _anonimo.PostAsJsonAsync("/api/auth/login", new { email = "rrhh@andes.cl", password = Clave });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task Administrador_no_puede_desactivarse_a_si_mismo()
    {
        var admin = await AdminAndesAsync();
        var miId = (await Json(await admin.GetAsync("/api/empresas/me/usuarios")))[0].GetProperty("usuarioId").GetInt32();

        Assert.Equal(HttpStatusCode.Forbidden, (await admin.DeleteAsync($"/api/empresas/me/usuarios/{miId}")).StatusCode);
    }

    [Fact]
    public async Task Empresa_no_ve_ni_desactiva_usuarios_de_otra_empresa()
    {
        var andes = await AdminAndesAsync();
        var idRrhhAndes = (await Json(await andes.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador()))).GetProperty("usuarioId").GetInt32();

        await _anonimo.PostAsJsonAsync("/api/empresas/registro",
            Registro(email: "admin@sur.cl", rut: RutSur, run: "10.000.004-0"));
        var sur = await _app.ClienteAutenticadoAsync("admin@sur.cl", Clave);

        var miembrosSur = await Json(await sur.GetAsync("/api/empresas/me/usuarios"));
        Assert.Equal(1, miembrosSur.GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await sur.DeleteAsync($"/api/empresas/me/usuarios/{idRrhhAndes}")).StatusCode);
    }

    // ---------- Roles del equipo (T-02) ----------

    // Entrada: administrador y reclutador. Acción: el reclutador lista el equipo y cambia roles.
    // Resultado: 403 en ambos (la lista trae correos de terceros).
    [Fact]
    public async Task Reclutador_no_lista_al_equipo_ni_cambia_roles()
    {
        var admin = await AdminAndesAsync();
        var idReclutador = (await Json(await admin.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador()))).GetProperty("usuarioId").GetInt32();
        var reclutador = await _app.ClienteAutenticadoAsync("rrhh@andes.cl", Clave);

        Assert.Equal(HttpStatusCode.Forbidden, (await reclutador.GetAsync("/api/empresas/me/usuarios")).StatusCode);
        var patch = await reclutador.PatchAsJsonAsync($"/api/empresas/me/usuarios/{idReclutador}/rol", new { rol = "Administrador" });
        Assert.Equal(HttpStatusCode.Forbidden, patch.StatusCode);
    }

    // Entrada: un administrador y un reclutador. Acción: ascender al reclutador, bajar al primer
    // administrador y luego intentar bajar al único que queda.
    // Resultado: 200, 200 y 400; la empresa nunca queda sin administrador activo.
    [Fact]
    public async Task Cambio_de_rol_conserva_al_menos_un_administrador_activo()
    {
        var admin = await AdminAndesAsync();
        var idReclutador = (await Json(await admin.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador()))).GetProperty("usuarioId").GetInt32();
        var idAdmin = (await Json(await admin.GetAsync("/api/empresas/me/usuarios"))).EnumerateArray()
            .Single(m => m.GetProperty("email").GetString() == "admin@andes.cl").GetProperty("usuarioId").GetInt32();

        var ascenso = await admin.PatchAsJsonAsync($"/api/empresas/me/usuarios/{idReclutador}/rol", new { rol = "Administrador" });
        var baja = await admin.PatchAsJsonAsync($"/api/empresas/me/usuarios/{idAdmin}/rol", new { rol = "Reclutador" });
        var nuevoAdmin = await _app.ClienteAutenticadoAsync("rrhh@andes.cl", Clave);
        var ultimo = await nuevoAdmin.PatchAsJsonAsync($"/api/empresas/me/usuarios/{idReclutador}/rol", new { rol = "Reclutador" });
        var invalido = await nuevoAdmin.PatchAsJsonAsync($"/api/empresas/me/usuarios/{idAdmin}/rol", new { rol = "Dueño" });

        Assert.Equal(HttpStatusCode.OK, ascenso.StatusCode);
        Assert.Equal(HttpStatusCode.OK, baja.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, ultimo.StatusCode);
        Assert.Contains("al menos un administrador", await ultimo.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, invalido.StatusCode);
        _app.EnBd(db => Assert.Equal("Administrador", db.UsuariosEmpresa.Single(m => m.UsuarioId == idReclutador).Rol));
        _app.EnBd(db => Assert.Contains(db.AuditoriaAccesoDatos, a => a.Accion == "CambioRol"));
    }

    [Fact]
    public async Task Administrador_puede_desactivar_a_otro_administrador_y_no_cambia_roles_ajenos()
    {
        var andes = await AdminAndesAsync();
        var id = (await Json(await andes.PostAsJsonAsync("/api/empresas/me/usuarios", Reclutador()))).GetProperty("usuarioId").GetInt32();
        await andes.PatchAsJsonAsync($"/api/empresas/me/usuarios/{id}/rol", new { rol = "Administrador" });
        await _anonimo.PostAsJsonAsync("/api/empresas/registro", Registro(email: "admin@sur.cl", rut: RutSur, run: "10.000.004-0"));
        var sur = await _app.ClienteAutenticadoAsync("admin@sur.cl", Clave);

        Assert.Equal(HttpStatusCode.NotFound,
            (await sur.PatchAsJsonAsync($"/api/empresas/me/usuarios/{id}/rol", new { rol = "Reclutador" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await andes.DeleteAsync($"/api/empresas/me/usuarios/{id}")).StatusCode);
    }

    // ---------- Catálogo ----------

    [Fact]
    public async Task Rubros_se_listan_con_Otro_al_final()
    {
        var rubros = await Json(await _anonimo.GetAsync("/api/rubros"));

        var nombres = rubros.EnumerateArray().Select(r => r.GetProperty("nombre").GetString()!).ToArray();
        Assert.Equal(["Salud", "Tecnología", "Otro"], nombres);
    }
}
