using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Data;
using ProviEmplea.Models;
using ProviEmplea.Services;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// GET /api/admin/estadisticas (PB_16, RF_08): métricas agregadas de empleabilidad.
/// Entrada: solicitudes y contrataciones sembradas. Acción: la OMIL consulta las métricas.
/// Resultado: conteos por etapa, tasa, tiempo medio y cifra Ley 21.015 con supresión de 1 a 4.
/// </summary>
public sealed class EstadisticasApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string Ruta = "/api/admin/estadisticas";
    private const string EmailAdmin = "admin@omil.estadisticas.invalid";
    private const string EmailEmpresa = "empresa@estadisticas.invalid";
    private static readonly DateTimeOffset Inicio = new(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly ApiFactory _app = new();
    private readonly int _empresaId;
    private int _vecinos;

    public EstadisticasApiTests()
    {
        _app.SembrarComunas();
        var rubro = _app.SembrarRubros();
        var empresaId = 0;
        _app.EnBd(db =>
        {
            empresaId = DatosPrueba.CrearEmpresa(db, rubro, EmailEmpresa, "ES-EMP-1", aprobada: true);
            DatosPrueba.CrearEmpresa(db, rubro, "pendiente@estadisticas.invalid", "ES-EMP-2", aprobada: false);
            DatosPrueba.CrearUsuario(db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada");
        });
        _empresaId = empresaId;
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Sin_solicitudes_las_metricas_quedan_en_cero_y_la_tasa_es_nula()
    {
        var e = await EstadisticasAsync();

        Assert.Equal(0, e.GetProperty("talentosEnVitrina").GetInt32());
        Assert.Equal(1, e.GetProperty("empresasAprobadas").GetInt32());
        Assert.Equal(0, e.GetProperty("solicitudesTotales").GetInt32());
        var porEstado = e.GetProperty("solicitudesPorEstado");
        Assert.Equal(
            ["NuevaSolicitud", "EnGestion", "DerivadoEmpresa", "Colocado", "CerradoSinColocacion"],
            porEstado.EnumerateObject().Select(p => p.Name));
        Assert.All(porEstado.EnumerateObject(), p => Assert.Equal(0, p.Value.GetInt32()));
        Assert.Equal(0, e.GetProperty("contratados").GetInt32());
        Assert.Equal(JsonValueKind.Null, e.GetProperty("tasaContratacion").ValueKind);
        Assert.Equal(JsonValueKind.Null, e.GetProperty("diasPromedioSolicitudAContratacion").ValueKind);
        Assert.Equal(0, e.GetProperty("contratadosLey21015").GetInt32());
    }

    [Fact]
    public async Task Cuenta_por_etapa_y_calcula_la_tasa_sobre_procesos_finalizados()
    {
        _app.EnBd(db =>
        {
            Sembrar(db, EstadosSolicitudTalento.NuevaSolicitud);
            Sembrar(db, EstadosSolicitudTalento.DerivadoEmpresa);
            Sembrar(db, EstadosSolicitudTalento.Colocado, diasHastaContratar: 10);
            Sembrar(db, EstadosSolicitudTalento.CerradoSinColocacion);
            Sembrar(db, EstadosSolicitudTalento.CerradoSinColocacion);
        });

        var e = await EstadisticasAsync();

        Assert.Equal(5, e.GetProperty("solicitudesTotales").GetInt32());
        var porEstado = e.GetProperty("solicitudesPorEstado");
        Assert.Equal(1, porEstado.GetProperty("NuevaSolicitud").GetInt32());
        Assert.Equal(1, porEstado.GetProperty("DerivadoEmpresa").GetInt32());
        Assert.Equal(0, porEstado.GetProperty("EnGestion").GetInt32());
        Assert.Equal(1, e.GetProperty("contratados").GetInt32());
        Assert.Equal(0.3333, e.GetProperty("tasaContratacion").GetDouble());   // 1 de 3 finalizados
        Assert.Equal(5, e.GetProperty("vecinosAprobados").GetInt32());         // el contratado sigue aprobado
        Assert.Equal(4, e.GetProperty("talentosEnVitrina").GetInt32());        // el contratado no
    }

    [Fact]
    public async Task Tiempo_medio_hasta_la_colocacion_usa_la_bitacora()
    {
        _app.EnBd(db =>
        {
            Sembrar(db, EstadosSolicitudTalento.Colocado, diasHastaContratar: 10);
            Sembrar(db, EstadosSolicitudTalento.Colocado, diasHastaContratar: 20.5);
        });

        var e = await EstadisticasAsync();

        Assert.Equal(15.3, e.GetProperty("diasPromedioSolicitudAContratacion").GetDouble());   // 15,25 redondeado
        Assert.Equal(1.0, e.GetProperty("tasaContratacion").GetDouble());
    }

    [Fact]
    public async Task Contratados_ley21015_se_informan_desde_cinco()
    {
        _app.EnBd(db =>
        {
            for (var i = 0; i < 5; i++) Sembrar(db, EstadosSolicitudTalento.Colocado, ley21015: true);
            Sembrar(db, EstadosSolicitudTalento.Colocado);                         // sin Ley 21.015
            Sembrar(db, EstadosSolicitudTalento.DerivadoEmpresa, ley21015: true);          // aún no contratado
        });

        var e = await EstadisticasAsync();

        Assert.Equal(5, e.GetProperty("contratadosLey21015").GetInt32());
        Assert.Equal(6, e.GetProperty("contratados").GetInt32());
    }

    [Fact]
    public async Task Contratados_ley21015_se_ocultan_si_son_entre_uno_y_cuatro()
    {
        _app.EnBd(db =>
        {
            for (var i = 0; i < 5; i++) Sembrar(db, EstadosSolicitudTalento.Colocado, ley21015: true);
            // Un vecino revoca el consentimiento de inclusión laboral: deja de contarse y quedan 4.
            var revoca = db.PerfilesLaborales.OrderBy(p => p.Id).First().UsuarioId;
            db.Consentimientos.Add(new Consentimiento
            {
                UsuarioId = revoca,
                Tipo = TiposConsentimiento.InclusionLaboral,
                Aceptado = false,
                VersionDocumento = "v1",
                UrlDocumento = "https://example.invalid",
                TextoConsentimiento = "revocación",
                FechaUtc = DateTime.UtcNow.AddMinutes(1),
                Origen = "Prueba",
            });
            db.SaveChanges();
        });

        var e = await EstadisticasAsync();

        Assert.Equal(JsonValueKind.Null, e.GetProperty("contratadosLey21015").ValueKind);
        Assert.Equal(5, e.GetProperty("contratados").GetInt32());
    }

    [Fact]
    public async Task Cierres_automaticos_por_colocacion_no_bajan_la_tasa()
    {
        _app.EnBd(db =>
        {
            Sembrar(db, EstadosSolicitudTalento.Colocado);
            Sembrar(db, EstadosSolicitudTalento.CerradoSinColocacion);
            var cerrada = Sembrar(db, EstadosSolicitudTalento.CerradoSinColocacion);
            cerrada.MotivoCierre = IntermediacionService.MotivoCierrePorColocacion;
            db.SaveChanges();
        });

        var e = await EstadisticasAsync();

        Assert.Equal(2, e.GetProperty("solicitudesPorEstado").GetProperty("CerradoSinColocacion").GetInt32());
        Assert.Equal(0.5, e.GetProperty("tasaContratacion").GetDouble());   // 1 de 2, sin el cierre automático
    }

    [Fact]
    public async Task Ley21015_no_cuenta_sin_consentimiento_ni_cuentas_inactivas()
    {
        _app.EnBd(db =>
        {
            for (var i = 0; i < 5; i++) Sembrar(db, EstadosSolicitudTalento.Colocado, ley21015: true);
            // Marcó la Ley 21.015 sin el consentimiento de inclusión laboral: no se cuenta.
            Sembrar(db, EstadosSolicitudTalento.Colocado, ley21015: true, consentimientoInclusion: false);
            // Cuenta desactivada (p. ej. anonimización solicitada): no se cuenta.
            var inactiva = Sembrar(db, EstadosSolicitudTalento.Colocado, ley21015: true);
            db.Usuarios.Single(u => u.PerfilLaboral!.Id == inactiva.PerfilLaboralId).Activo = false;
            db.SaveChanges();
        });

        var e = await EstadisticasAsync();

        Assert.Equal(5, e.GetProperty("contratadosLey21015").GetInt32());
        Assert.Equal(7, e.GetProperty("contratados").GetInt32());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, null)]
    [InlineData(4, null)]
    [InlineData(5, 5)]
    [InlineData(12, 12)]
    public void Supresion_de_cifras_pequenas(int cantidad, int? esperado) =>
        Assert.Equal(esperado, EstadisticasService.Suprimir(cantidad));

    [Fact]
    public async Task Contratar_por_la_api_reduce_los_talentos_en_vitrina()
    {
        string codigo = "";
        _app.EnBd(db =>
        {
            codigo = DatosPrueba.CrearVecinoConPerfil(
                db, "api@estadisticas.invalid", "Analista", "Universitaria", 3, null, null, null);
            DatosPrueba.AutorizarContacto(db, "api@estadisticas.invalid");
        });
        using var admin = await AdminAsync();
        using var empresa = await _app.ClienteAutenticadoAsync(EmailEmpresa, Clave);
        var creada = await empresa.PostAsJsonAsync("/api/empresas/me/solicitudes-talento",
            new { codigosTalento = new[] { codigo } });
        var id = (await creada.Content.ReadFromJsonAsync<JsonElement>())[0].GetProperty("id").GetInt32();
        Assert.Equal(1, (await EstadisticasAsync()).GetProperty("talentosEnVitrina").GetInt32());
        await admin.PatchAsync($"/api/admin/solicitudes-talento/{id}/autorizar", content: null);

        await admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{id}/estado",
            new { estado = "DerivadoEmpresa", observacion = "Se deriva a la empresa." });
        var contratacion = await admin.PatchAsJsonAsync($"/api/omil/intermediaciones/{id}/estado",
            new { estado = "Colocado", observacion = "La empresa contrató al talento." });

        Assert.Equal(HttpStatusCode.OK, contratacion.StatusCode);
        var e = await EstadisticasAsync();
        Assert.Equal(0, e.GetProperty("talentosEnVitrina").GetInt32());
        Assert.Equal(1, e.GetProperty("contratados").GetInt32());
        Assert.True(e.GetProperty("diasPromedioSolicitudAContratacion").GetDouble() >= 0);
    }

    [Fact]
    public async Task Estadisticas_requieren_admin()
    {
        using var empresa = await _app.ClienteAutenticadoAsync(EmailEmpresa, Clave);
        using var anonimo = _app.CreateClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Ruta)).StatusCode);
    }

    // ---------- Rango de fechas y rankings (T-09) ----------

    // Entrada: tres solicitudes los días 2, 3 y 4 de noviembre. Acción: pedir solo el 3 y 4.
    // Resultado: cuenta 2; un rango sin datos da ceros y tasa nula; desde > hasta da 400.
    [Fact]
    public async Task Rango_de_fechas_acota_las_solicitudes()
    {
        _app.EnBd(db =>
        {
            Sembrar(db, EstadosSolicitudTalento.EnGestion);          // 2/11
            Sembrar(db, EstadosSolicitudTalento.Colocado);           // 3/11
            Sembrar(db, EstadosSolicitudTalento.DerivadoEmpresa);    // 4/11
        });
        using var admin = await AdminAsync();

        var rango = await (await admin.GetAsync($"{Ruta}?desde=2026-11-03&hasta=2026-11-04")).Content.ReadFromJsonAsync<JsonElement>();
        var vacio = await (await admin.GetAsync($"{Ruta}?desde=2025-01-01&hasta=2025-01-31")).Content.ReadFromJsonAsync<JsonElement>();
        var invertido = await admin.GetAsync($"{Ruta}?desde=2026-11-05&hasta=2026-11-01");

        Assert.Equal(2, rango.GetProperty("solicitudesTotales").GetInt32());
        Assert.Equal(1, rango.GetProperty("contratados").GetInt32());
        Assert.Equal("2026-11-03", rango.GetProperty("desde").GetString());
        Assert.Equal(0, vacio.GetProperty("solicitudesTotales").GetInt32());
        Assert.Equal(JsonValueKind.Null, vacio.GetProperty("tasaContratacion").ValueKind);
        Assert.Equal(JsonValueKind.Null, vacio.GetProperty("diasPromedioPrimeraGestion").ValueKind);
        Assert.Empty(vacio.GetProperty("carrerasMasSolicitadas").EnumerateArray());
        Assert.Equal(HttpStatusCode.BadRequest, invertido.StatusCode);
    }

    // Entrada: 6 colocados con Ley 21.015 en días distintos. Acción: pedir un rango que deja 5.
    // Resultado: la cifra Ley sigue siendo 6 (total), así dos rangos no permiten restar y deducir a
    // una persona; las demás cifras sí se acotan.
    [Fact]
    public async Task Cifra_ley21015_no_se_acota_por_rango()
    {
        _app.EnBd(db => { for (var i = 0; i < 6; i++) Sembrar(db, EstadosSolicitudTalento.Colocado, ley21015: true); });
        using var admin = await AdminAsync();

        var acotada = await (await admin.GetAsync($"{Ruta}?desde=2026-11-03")).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(5, acotada.GetProperty("contratados").GetInt32());
        Assert.Equal(6, acotada.GetProperty("contratadosLey21015").GetInt32());
    }

    // Entrada: perfiles solicitados con carreras y competencias repetidas (con y sin tilde).
    // Resultado: rankings ordenados por cantidad y días promedio a la primera acción OMIL.
    [Fact]
    public async Task Rankings_y_tiempo_a_la_primera_gestion()
    {
        _app.EnBd(db =>
        {
            foreach (var (estado, carrera, competencias) in new[]
            {
                (EstadosSolicitudTalento.Colocado, "Contador", "Excel, SAP"),
                (EstadosSolicitudTalento.Colocado, "Contador", "excel"),
                (EstadosSolicitudTalento.NuevaSolicitud, "Bodeguero", "Grúa horquilla, Excel"),
            })
            {
                var s = Sembrar(db, estado, diasHastaContratar: 4);
                var perfil = db.PerfilesLaborales.Single(p => p.Id == s.PerfilLaboralId);
                perfil.CarreraOcupacion = carrera;
                perfil.CompetenciasTecnicas = competencias;
            }
            db.SaveChanges();
        });

        var e = await EstadisticasAsync();

        var carreras = e.GetProperty("carrerasMasSolicitadas").EnumerateArray().ToArray();
        Assert.Equal("Contador", carreras[0].GetProperty("nombre").GetString());
        Assert.Equal(2, carreras[0].GetProperty("cantidad").GetInt32());
        var competencias = e.GetProperty("competenciasMasSolicitadas").EnumerateArray().ToArray();
        Assert.Equal("Excel", competencias[0].GetProperty("nombre").GetString());
        Assert.Equal(3, competencias[0].GetProperty("cantidad").GetInt32());
        Assert.Equal(4.0, e.GetProperty("diasPromedioPrimeraGestion").GetDouble());   // solo los casos con acción OMIL
    }

    /// <summary>Vecino aprobado con una solicitud en el estado pedido (coherente con V16).</summary>
    private SolicitudTalento Sembrar(ApplicationDbContext db, string estado, double diasHastaContratar = 5,
        bool ley21015 = false, bool? consentimientoInclusion = null)
    {
        var n = ++_vecinos;
        var codigo = DatosPrueba.CrearVecinoConPerfil(db, $"v{n}@estadisticas.invalid", "Analista",
            "Universitaria", 2, null, null, null, ley21015: ley21015, consentimientoInclusion: consentimientoInclusion);
        CodigoTalento.TryParse(codigo, out var perfilId);
        var fechaSolicitud = Inicio.AddDays(n);
        var solicitud = new SolicitudTalento
        {
            EmpresaId = _empresaId,
            PerfilLaboralId = perfilId,
            Estado = estado,
            ProcesoActivo = EstadosSolicitudTalento.Activos.Contains(estado),
            MotivoCierre = estado == EstadosSolicitudTalento.CerradoSinColocacion ? "Cierre de prueba en estadísticas." : null,
            FechaSolicitudUtc = fechaSolicitud,
        };
        if (estado == EstadosSolicitudTalento.Colocado)
        {
            var fecha = fechaSolicitud.AddDays(diasHastaContratar);
            db.PerfilesLaborales.Single(p => p.Id == perfilId).FechaContratacionUtc = fecha;
            solicitud.Bitacora.Add(new BitacoraIntermediacion
            {
                ActorUsuarioId = 1,
                ActorRol = "AdminOMIL",
                TipoAccion = TiposAccionIntermediacion.CambioEstado,
                EstadoAnterior = EstadosSolicitudTalento.DerivadoEmpresa,
                EstadoNuevo = EstadosSolicitudTalento.Colocado,
                Observacion = "Colocación de prueba.",
                FechaRegistro = fecha,
            });
        }
        db.SolicitudesTalento.Add(solicitud);
        db.SaveChanges();
        return solicitud;
    }

    private Task<HttpClient> AdminAsync() => _app.ClienteAutenticadoAsync(EmailAdmin, Clave);

    private async Task<JsonElement> EstadisticasAsync()
    {
        using var admin = await AdminAsync();
        var respuesta = await admin.GetAsync(Ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return await respuesta.Content.ReadFromJsonAsync<JsonElement>();
    }
}
