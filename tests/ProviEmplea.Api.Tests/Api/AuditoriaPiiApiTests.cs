using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using ProviEmplea.Api.Tests.Soporte;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// PB_19 / RNF_01: ninguna petición HTTP de una empresa o de un anónimo entrega datos personales
/// de un vecino. Recorre TODAS las rutas GET registradas en la API (incluidas las que se agreguen
/// después), con un vecino cuyo nombre, correo, RUN y teléfono son reconocibles y una solicitud
/// en EnGestion (el caso en que la empresa ve más datos: el CV ciego).
/// </summary>
public sealed partial class AuditoriaPiiApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string EmailVecino = "rosalinda.quiroga@auditoria.invalid";
    private const string EmailEmpresa = "empresa@auditoria.invalid";
    private const string EmailAdmin = "admin@auditoria.invalid";
    private const string Nombre = "Rosalinda Quiroga Belmar";
    private const string Run = "17654321-5";
    private const string Telefono = "+56 9 8765 4321";

    // Lo que no puede aparecer en ninguna respuesta para la empresa (comparado sin espacios ni puntos).
    private static readonly string[] DatosPersonales =
        ["rosalinda", "quiroga", "belmar", "rosalinda.quiroga@auditoria.invalid", "17654321", "987654321"];

    private readonly ApiFactory _app = new();
    private readonly string _codigo;

    public AuditoriaPiiApiTests()
    {
        _app.SembrarComunas();
        var rubro = _app.SembrarRubros();
        string codigo = "";
        _app.EnBd(db =>
        {
            codigo = DatosPrueba.CrearVecinoConPerfil(db, EmailVecino, "Analista contable", "Universitaria",
                5, "Excel, SAP", "Inglés", 1_000_000, nombre: Nombre);
            var vecino = db.Usuarios.Single(u => u.Email == EmailVecino);
            vecino.Run = Run;
            vecino.Telefono = Telefono;
            DatosPrueba.CrearEmpresa(db, rubro, EmailEmpresa, "AUD-EMP-1", aprobada: true);
            DatosPrueba.CrearUsuario(db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada");
            db.SaveChanges();
        });
        _codigo = codigo;
    }

    public void Dispose() => _app.Dispose();

    // Entrada: vecino con PII conocida y solicitud en EnGestion. Acción: la empresa llama a cada GET
    // de la API. Resultado: ninguna respuesta exitosa contiene su PII; las rutas de OMIL, admin y
    // vecino responden 403; y la empresa sí obtiene la vitrina, el detalle y el CV ciego.
    [Fact]
    public async Task Ninguna_ruta_entrega_datos_personales_a_la_empresa()
    {
        var id = await SolicitudEnGestionAsync();
        using var empresa = await _app.ClienteAutenticadoAsync(EmailEmpresa, Clave);
        var exitosas = new List<string>();

        foreach (var (plantilla, _) in RutasGet())
        {
            var ruta = Concretar(plantilla, id);
            var respuesta = await empresa.GetAsync(ruta);
            var cuerpo = await respuesta.Content.ReadAsStringAsync();

            if (respuesta.IsSuccessStatusCode)
            {
                exitosas.Add(plantilla);
                Assert.True(SinDatosPersonales(cuerpo), $"{ruta} entrega datos personales del vecino a la empresa");
            }
            if (EsRutaDeOtroRol(plantilla))
                Assert.True(respuesta.StatusCode == HttpStatusCode.Forbidden, $"{ruta}: {(int)respuesta.StatusCode}, se esperaba 403");
        }

        // Si la empresa no llegara a estas rutas, la prueba pasaría sin revisar nada.
        Assert.Contains("api/talentos", exitosas);
        Assert.Contains("api/talentos/{codigo}", exitosas);
        Assert.Contains("api/empresas/me/solicitudes-talento/{id:int}/cv-ciego", exitosas);
        Assert.Contains("api/empresa/intermediaciones", exitosas);
    }

    // Entrada: sin token. Acción: GET a cada ruta. Resultado: las públicas responden sin PII y
    // todas las demás exigen autenticación (401).
    [Fact]
    public async Task Sin_sesion_solo_responden_las_rutas_publicas_y_sin_datos_personales()
    {
        var id = await SolicitudEnGestionAsync();
        using var anonimo = _app.CreateClient();

        foreach (var (plantilla, publica) in RutasGet())
        {
            var ruta = Concretar(plantilla, id);
            var respuesta = await anonimo.GetAsync(ruta);
            if (publica)
            {
                Assert.True(respuesta.IsSuccessStatusCode, $"{ruta}: {(int)respuesta.StatusCode}");
                Assert.True(SinDatosPersonales(await respuesta.Content.ReadAsStringAsync()), $"{ruta} entrega PII");
            }
            else
            {
                Assert.True(respuesta.StatusCode == HttpStatusCode.Unauthorized, $"{ruta}: {(int)respuesta.StatusCode}, se esperaba 401");
            }
        }
    }

    // Control positivo: la OMIL sí ve los datos del vecino en el detalle del caso. Demuestra que la
    // búsqueda de PII de las otras pruebas encuentra los datos cuando están en la respuesta.
    [Fact]
    public async Task La_omil_si_ve_los_datos_personales_del_caso()
    {
        var id = await SolicitudEnGestionAsync();
        using var admin = await _app.ClienteAutenticadoAsync(EmailAdmin, Clave);

        var cuerpo = await admin.GetStringAsync($"/api/omil/intermediaciones/{id}");

        Assert.False(SinDatosPersonales(cuerpo));
    }

    // Entrada: cualquier petición, exitosa o rechazada. Acción: GET público y GET sin sesión a una ruta
    // protegida. Resultado: ambas respuestas llevan X-Content-Type-Options: nosniff (hallazgo ZAP 10021).
    [Theory]
    [InlineData("/api/comunas")]
    [InlineData("/api/talentos")]
    public async Task Las_respuestas_indican_nosniff(string ruta)
    {
        using var anonimo = _app.CreateClient();

        var respuesta = await anonimo.GetAsync(ruta);

        Assert.Equal("nosniff", Assert.Single(respuesta.Headers.GetValues("X-Content-Type-Options")));
    }

    /// <summary>Plantillas de todas las rutas GET y si son públicas (sin [Authorize] o con [AllowAnonymous]).</summary>
    private IEnumerable<(string Plantilla, bool Publica)> RutasGet()
    {
        using var _ = _app.CreateClient(); // arranca el host para poblar las rutas
        return _app.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.Contains("GET") == true)
            .Select(e => (e.RoutePattern.RawText!.TrimStart('/'),
                e.Metadata.GetMetadata<IAllowAnonymous>() is not null || e.Metadata.GetMetadata<IAuthorizeData>() is null))
            .Where(r => r.Item1.StartsWith("api/"))
            .Distinct()
            .ToList();
    }

    /// <summary>Reemplaza los parámetros conocidos; uno nuevo hace fallar la prueba para que se agregue aquí.</summary>
    private string Concretar(string plantilla, int id)
    {
        var vecinoId = 0;
        _app.EnBd(db => vecinoId = db.PerfilesLaborales.First().UsuarioId);
        var ruta = "/" + plantilla.Replace("{id:int}", id.ToString()).Replace("{codigo}", _codigo)
            .Replace("{vecinoId:int}", vecinoId.ToString());
        Assert.False(ruta.Contains('{'), $"Parámetro de ruta sin valor de prueba: {plantilla}");
        return ruta;
    }

    private static bool EsRutaDeOtroRol(string plantilla) =>
        plantilla.StartsWith("api/admin/") || plantilla.StartsWith("api/omil/") || plantilla.StartsWith("api/vecinos/me");

    private static bool SinDatosPersonales(string cuerpo)
    {
        var normalizado = Separadores().Replace(cuerpo.ToLowerInvariant(), "");
        return !DatosPersonales.Any(dato => normalizado.Contains(Separadores().Replace(dato, "")));
    }

    // Espacios, puntos y guiones: "+56 9 8765 4321" y "17.654.321-5" se comparan como dígitos seguidos.
    [GeneratedRegex(@"[\s.\-]")]
    private static partial Regex Separadores();

    /// <summary>La empresa solicita al vecino y la OMIL autoriza: queda en EnGestion (CV ciego disponible).</summary>
    private async Task<int> SolicitudEnGestionAsync()
    {
        using var empresa = await _app.ClienteAutenticadoAsync(EmailEmpresa, Clave);
        var creada = await empresa.PostAsJsonAsync("/api/empresas/me/solicitudes-talento", new { codigosTalento = new[] { _codigo } });
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        // La única escritura de la empresa sobre el vecino: su respuesta tampoco trae datos personales.
        Assert.True(SinDatosPersonales(await creada.Content.ReadAsStringAsync()), "POST de solicitud entrega PII");
        var id = (await creada.Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("id").GetInt32();

        using var admin = await _app.ClienteAutenticadoAsync(EmailAdmin, Clave);
        var autorizada = await admin.PatchAsync($"/api/admin/solicitudes-talento/{id}/autorizar", null);
        Assert.Equal(HttpStatusCode.OK, autorizada.StatusCode);
        return id;
    }
}
