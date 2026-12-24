using System.Net;
using ClosedXML.Excel;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Api;

/// <summary>
/// GET /api/admin/reportes/excel (T-10, RF_08): reporte Excel de gestión para la OMIL.
/// Entrada: un vecino con datos personales reconocibles, una empresa y solicitudes en fechas
/// conocidas. Acción: la OMIL descarga el reporte. Resultado: cuatro hojas sin datos personales,
/// acotadas al rango pedido, y una fila de auditoría por descarga.
/// </summary>
public sealed class ReportesExcelApiTests : IDisposable
{
    private const string Clave = "Clave2026!";
    private const string Ruta = "/api/admin/reportes/excel";
    private const string EmailAdmin = "admin@omil.reportes.invalid";
    private const string EmailEmpresa = "empresa@reportes.invalid";
    private const string EmailVecino = "rosalinda.quiroga@reportes.invalid";
    private const string Formula = "=HYPERLINK(\"http://x.invalid\",\"y\")";
    private static readonly string[] DatosPersonales =
        ["rosalinda", "quiroga", "belmar", EmailVecino, "17654321", "987654321"];

    private readonly ApiFactory _app = new();
    private readonly string _codigo;

    public ReportesExcelApiTests()
    {
        _app.SembrarComunas();
        var rubro = _app.SembrarRubros();
        var codigo = "";
        _app.EnBd(db =>
        {
            var empresaId = DatosPrueba.CrearEmpresa(db, rubro, EmailEmpresa, "RX-EMP-1", aprobada: true);
            db.Empresas.Single(e => e.Id == empresaId).RazonSocial = Formula;   // texto hostil del registro
            DatosPrueba.CrearUsuario(db, EmailAdmin, Clave, tipo: "AdminOMIL", estado: "Aprobada");
            codigo = DatosPrueba.CrearVecinoConPerfil(db, EmailVecino, "Analista contable", "Universitaria",
                5, "Excel", null, null, nombre: "Rosalinda Quiroga Belmar");
            var vecino = db.Usuarios.Single(u => u.Email == EmailVecino);
            vecino.Run = "17654321-5";
            vecino.Telefono = "+56 9 8765 4321";
            CodigoTalento.TryParse(codigo, out var perfilId);
            foreach (var dia in new[] { 1, 15 })
                db.SolicitudesTalento.Add(new SolicitudTalento
                {
                    EmpresaId = empresaId,
                    PerfilLaboralId = perfilId,
                    Estado = EstadosSolicitudTalento.CerradoSinColocacion,
                    ProcesoActivo = false,
                    MotivoCierre = "Cierre de prueba del reporte.",
                    FechaSolicitudUtc = new DateTimeOffset(2026, 11, dia, 12, 0, 0, TimeSpan.Zero),
                });
            db.SaveChanges();
        });
        _codigo = codigo;
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task Entrega_cuatro_hojas_sin_datos_personales_y_audita_la_descarga()
    {
        var auditoriasAntes = 0;
        _app.EnBd(db => auditoriasAntes = db.AuditoriaAccesoDatos.Count());
        using var libro = await DescargarAsync(Ruta);

        Assert.Equal(["Resumen", "Solicitudes", "Empresas", "Talentos"], libro.Worksheets.Select(h => h.Name));
        var texto = string.Join("|", libro.Worksheets.SelectMany(h => h.CellsUsed()).Select(c => c.GetFormattedString()))
            .ToLowerInvariant().Replace(" ", "").Replace(".", "").Replace("-", "");
        Assert.All(DatosPersonales, d => Assert.DoesNotContain(d.Replace(".", "").Replace("-", ""), texto));

        var talentos = libro.Worksheet("Talentos");
        Assert.Equal(_codigo, talentos.Cell(2, 1).GetString());
        Assert.Equal("Analista contable", talentos.Cell(2, 2).GetString());

        // La razón social con forma de fórmula queda como texto: Excel no la ejecuta al abrir.
        var empresa = libro.Worksheet("Empresas").Cell(2, 1);
        Assert.False(empresa.HasFormula);
        Assert.Equal(Formula, empresa.GetString());

        List<AuditoriaAccesoDatos> auditoria = [];
        _app.EnBd(db => auditoria = db.AuditoriaAccesoDatos.OrderBy(a => a.Id).ToList());
        Assert.Equal(auditoriasAntes + 1, auditoria.Count);
        Assert.Equal(("Exportacion", "ReporteExcel", "inicio..hoy"), (auditoria[^1].Accion, auditoria[^1].Recurso, auditoria[^1].RecursoId));
    }

    [Fact]
    public async Task Con_rango_solo_lista_las_solicitudes_creadas_en_el()
    {
        using var libro = await DescargarAsync($"{Ruta}?desde=2026-11-10&hasta=2026-11-20");

        var solicitudes = libro.Worksheet("Solicitudes");
        Assert.Equal(2, solicitudes.LastRowUsed()!.RowNumber());   // encabezado + la del 15/11
        Assert.Equal(_codigo, solicitudes.Cell(2, 1).GetString());
        var resumen = libro.Worksheet("Resumen");
        Assert.Equal("2026-11-10", resumen.Cell(2, 2).GetString());
        var ley = resumen.Column(1).CellsUsed().Single(c => c.GetString().StartsWith("Contratados Ley 21.015"));
        Assert.Equal(0, ley.CellRight().GetValue<int>());   // 0 se informa; de 1 a 4 se oculta
    }

    [Fact]
    public async Task Cifra_ley21015_entre_uno_y_cuatro_se_oculta_en_el_resumen()
    {
        _app.EnBd(db =>
        {
            var codigo = DatosPrueba.CrearVecinoConPerfil(db, "ley@reportes.invalid", "Operario", "Media",
                1, null, null, null, ley21015: true);
            CodigoTalento.TryParse(codigo, out var perfilId);
            db.SolicitudesTalento.Add(new SolicitudTalento
            {
                EmpresaId = db.Empresas.Single().Id,
                PerfilLaboralId = perfilId,
                Estado = EstadosSolicitudTalento.Colocado,
                ProcesoActivo = false,
            });
            db.SaveChanges();
        });

        using var libro = await DescargarAsync(Ruta);

        var ley = libro.Worksheet("Resumen").Column(1).CellsUsed()
            .Single(c => c.GetString().StartsWith("Contratados Ley 21.015")).CellRight();
        Assert.Equal("Entre 1 y 4 (oculto)", ley.GetString());   // dato de salud: nunca el número
    }

    [Fact]
    public async Task Rango_invertido_responde_400()
    {
        using var admin = await _app.ClienteAutenticadoAsync(EmailAdmin, Clave);
        var respuesta = await admin.GetAsync($"{Ruta}?desde=2026-11-20&hasta=2026-11-10");
        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
    }

    [Fact]
    public async Task Solo_la_omil_puede_descargarlo()
    {
        using var empresa = await _app.ClienteAutenticadoAsync(EmailEmpresa, Clave);
        using var vecino = await _app.ClienteAutenticadoAsync(EmailVecino, Clave);
        using var anonimo = _app.CreateClient();

        Assert.Equal(HttpStatusCode.Forbidden, (await empresa.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await vecino.GetAsync(Ruta)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync(Ruta)).StatusCode);
        _app.EnBd(db => Assert.Equal(0, db.AuditoriaAccesoDatos.Count(a => a.Recurso == "ReporteExcel")));
    }

    private async Task<XLWorkbook> DescargarAsync(string ruta)
    {
        using var admin = await _app.ClienteAutenticadoAsync(EmailAdmin, Clave);
        var respuesta = await admin.GetAsync(ruta);
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            respuesta.Content.Headers.ContentType?.MediaType);
        Assert.True(respuesta.Headers.CacheControl?.NoStore);
        return new XLWorkbook(await respuesta.Content.ReadAsStreamAsync());
    }
}
