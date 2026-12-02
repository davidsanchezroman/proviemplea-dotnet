using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// GET /api/admin/solicitudes-talento[/{id}] (PB_16, RF_08): seguimiento de la OMIL,
/// paginado por estado y sin datos personales del vecino.
/// </summary>
public sealed class SeguimientoSolicitudesApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string Ruta = "/api/admin/solicitudes-talento";
    private const string EmailAdmin = "admin@omil.seguimiento.invalid";
    private const string EmailEmpresa = "empresa@seguimiento.invalid";
    private readonly ApiFactory _app = new();
    private readonly int[] _solicitudes;

    public SeguimientoSolicitudesApiTests()
    {
        _app.SembrarComunas();
        var rubro = _app.SembrarRubros();
        var ids = new int[3];
        // Tres solicitudes de días consecutivos; la tercera (Autorizada) no tiene historial,
        // como las anteriores a V16 sin reconstruir: su último cambio es la fecha de solicitud.
        _app.EnBd(db =>
        {
            var empresaId = DatosPrueba.CrearEmpresa(db, rubro, EmailEmpresa, "SG-EMP-1", aprobada: true);
            DatosPrueba.CrearUsuario(db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada");
            var inicio = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
            string[] estados = ["Pendiente OMIL", "Pendiente OMIL", "Autorizada"];
            for (var i = 0; i < 3; i++)
            {
                var codigo = DatosPrueba.CrearVecinoConPerfil(db, $"v{i}@seguimiento.invalid", "Analista",
                    "Universitaria", 2, null, null, null, nombre: $"Vecina Secreta {i}");
                CodigoTalento.TryParse(codigo, out var perfilId);
                var solicitud = new SolicitudTalento
                {
                    EmpresaId = empresaId,
                    PerfilLaboralId = perfilId,
                    Estado = estados[i],
                    FechaSolicitudUtc = inicio.AddDays(i),
                };
                if (i < 2)
                    solicitud.Historial.Add(new HistorialEtapaSolicitud
                    {
                        EstadoNuevo = "Pendiente OMIL", FechaUtc = inicio.AddDays(i).AddHours(1),
                    });
                db.SolicitudesTalento.Add(solicitud);
                db.SaveChanges();
                ids[i] = solicitud.Id;
            }
        });
        _solicitudes = ids;
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Listado_filtra_por_estado_y_pagina()
    {
        using var admin = await AdminAsync();

        var pagina = await Json(await admin.GetAsync($"{Ruta}?estado=Pendiente%20OMIL&tamanoPagina=1"));

        Assert.Equal(2, pagina.GetProperty("totalResultados").GetInt32());
        Assert.Equal(2, pagina.GetProperty("totalPaginas").GetInt32());
        var unica = Assert.Single(pagina.GetProperty("resultados").EnumerateArray());
        Assert.Equal(_solicitudes[0], unica.GetProperty("id").GetInt32());   // la más antigua primero
        Assert.Equal("Pendiente OMIL", unica.GetProperty("estado").GetString());
        Assert.StartsWith("TAL-", unica.GetProperty("codigoTalento").GetString());
        Assert.Equal("Empresa SG-EMP-1", unica.GetProperty("razonSocial").GetString());
    }

    [Fact]
    public async Task Segunda_pagina_trae_la_siguiente_solicitud()
    {
        using var admin = await AdminAsync();

        var pagina = await Json(await admin.GetAsync($"{Ruta}?estado=Pendiente%20OMIL&tamanoPagina=1&pagina=2"));

        Assert.Equal(_solicitudes[1], Assert.Single(pagina.GetProperty("resultados").EnumerateArray())
            .GetProperty("id").GetInt32());
    }

    [Fact]
    public async Task Listado_sin_estado_devuelve_todas()
    {
        using var admin = await AdminAsync();

        var pagina = await Json(await admin.GetAsync(Ruta));

        Assert.Equal(3, pagina.GetProperty("totalResultados").GetInt32());
        Assert.Equal(_solicitudes, pagina.GetProperty("resultados").EnumerateArray()
            .Select(r => r.GetProperty("id").GetInt32()).ToArray());
    }

    [Fact]
    public async Task Listado_informa_la_fecha_del_ultimo_cambio()
    {
        using var admin = await AdminAsync();
        var inicio = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);

        var filas = (await Json(await admin.GetAsync(Ruta))).GetProperty("resultados").EnumerateArray().ToList();

        // Con historial: la fecha de su último cambio. Sin historial: la fecha de la solicitud.
        Assert.Equal(inicio.AddHours(1), filas[0].GetProperty("fechaUltimoCambioUtc").GetDateTimeOffset());
        Assert.Equal(inicio.AddDays(2), filas[2].GetProperty("fechaUltimoCambioUtc").GetDateTimeOffset());
    }

    [Fact]
    public async Task Listado_y_detalle_no_exponen_datos_personales_del_vecino()
    {
        using var admin = await AdminAsync();

        var listado = await admin.GetAsync(Ruta);
        var detalle = await admin.GetAsync($"{Ruta}/{_solicitudes[0]}");

        string[] camposSolicitud =
        [
            "id", "codigoTalento", "empresaId", "razonSocial", "estado", "procesoActivo",
            "fechaSolicitudUtc", "fechaAutorizacionUtc", "fechaUltimoCambioUtc",
        ];
        foreach (var fila in (await Json(listado)).GetProperty("resultados").EnumerateArray())
            Assert.Equal(camposSolicitud, fila.EnumerateObject().Select(p => p.Name));
        var cuerpo = await Json(detalle);
        Assert.Equal(camposSolicitud, cuerpo.GetProperty("solicitud").EnumerateObject().Select(p => p.Name));
        Assert.All(cuerpo.GetProperty("historial").EnumerateArray(), e => Assert.Equal(
            ["estadoAnterior", "estadoNuevo", "motivo", "fechaUtc"], e.EnumerateObject().Select(p => p.Name)));
        foreach (var texto in new[] { await listado.Content.ReadAsStringAsync(), await detalle.Content.ReadAsStringAsync() })
        {
            Assert.DoesNotContain("Vecina Secreta", texto);
            Assert.DoesNotContain("@seguimiento.invalid", texto);
        }
    }

    [Theory]
    [InlineData("?estado=Foo")]
    [InlineData("?estado=Aprobada")]
    [InlineData("?tamanoPagina=51")]
    [InlineData("?tamanoPagina=0")]
    [InlineData("?pagina=0")]
    public async Task Parametros_invalidos_dan_400(string query)
    {
        using var admin = await AdminAsync();

        var respuesta = await admin.GetAsync(Ruta + query);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Detalle_incluye_historial_en_orden()
    {
        using var admin = await AdminAsync();
        var id = _solicitudes[2];   // Autorizada en la siembra; se registra Entrevista y luego Cerrada
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"{Ruta}/{id}/etapa",
            new { estado = "Entrevista" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PatchAsJsonAsync($"{Ruta}/{id}/etapa",
            new { estado = "Cerrada", motivo = "El vecino desistió del proceso." })).StatusCode);

        var detalle = await Json(await admin.GetAsync($"{Ruta}/{id}"));

        var solicitud = detalle.GetProperty("solicitud");
        Assert.Equal("Cerrada", solicitud.GetProperty("estado").GetString());
        Assert.False(solicitud.GetProperty("procesoActivo").GetBoolean());
        var etapas = detalle.GetProperty("historial").EnumerateArray().ToList();
        Assert.Equal(["Entrevista", "Cerrada"],
            etapas.Select(e => e.GetProperty("estadoNuevo").GetString()));
        Assert.Equal("Autorizada", etapas[0].GetProperty("estadoAnterior").GetString());
        Assert.Equal("El vecino desistió del proceso.", etapas[1].GetProperty("motivo").GetString());
        Assert.Equal(etapas[1].GetProperty("fechaUtc").GetDateTimeOffset(),
            solicitud.GetProperty("fechaUltimoCambioUtc").GetDateTimeOffset());
        Assert.DoesNotContain("actorUsuarioId", detalle.GetRawText());
    }

    [Fact]
    public async Task Detalle_muestra_la_creacion_con_estado_anterior_nulo()
    {
        using var admin = await AdminAsync();

        var detalle = await Json(await admin.GetAsync($"{Ruta}/{_solicitudes[0]}"));

        var creacion = Assert.Single(detalle.GetProperty("historial").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, creacion.GetProperty("estadoAnterior").ValueKind);
        Assert.Equal("Pendiente OMIL", creacion.GetProperty("estadoNuevo").GetString());
    }

    [Fact]
    public async Task Detalle_inexistente_da_404()
    {
        using var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"{Ruta}/999")).StatusCode);
    }

    [Fact]
    public async Task Listado_y_detalle_requieren_admin()
    {
        using var empresa = await _app.ClienteAutenticadoAsync(EmailEmpresa, Clave);
        using var anonimo = _app.CreateClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync($"{Ruta}/{_solicitudes[0]}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Ruta)).StatusCode);
    }

    private Task<HttpClient> AdminAsync() => _app.ClienteAutenticadoAsync(EmailAdmin, Clave);

    private static async Task<JsonElement> Json(HttpResponseMessage respuesta)
    {
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>();
    }
}
