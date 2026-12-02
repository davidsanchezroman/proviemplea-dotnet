using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Services;

namespace ProviEmplea.Api.Tests.Services;

/// <summary>
/// Reglas de SolicitudTalentoService que no se ven por HTTP (PB_16): dos administradores
/// cambiando la misma solicitud a la vez, y la regla de 1 a 50 códigos por lote (PB_12).
/// </summary>
public sealed class SolicitudTalentoServiceTests
{
    private readonly DbContextOptions<ContextoPruebas> _opciones =
        new DbContextOptionsBuilder<ContextoPruebas>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    [Fact]
    public async Task Cambio_concurrente_de_etapa_responde_conflicto()
    {
        var (solicitudId, adminId) = SembrarSolicitudAutorizada();

        using var ctx1 = new ContextoPruebas(_opciones);
        using var ctx2 = new ContextoPruebas(_opciones);
        // ctx2 carga la solicitud antes de que ctx1 guarde su cambio.
        _ = await ctx2.SolicitudesTalento.Include(s => s.PerfilLaboral).SingleAsync(s => s.Id == solicitudId);
        var servicio1 = Servicio(ctx1);
        var servicio2 = Servicio(ctx2);

        var primero = await servicio1.CambiarEtapaAsync(adminId, solicitudId,
            new CambiarEtapaSolicitudDto { Estado = EstadosSolicitudTalento.Entrevista });
        var segundo = await servicio2.CambiarEtapaAsync(adminId, solicitudId,
            new CambiarEtapaSolicitudDto { Estado = EstadosSolicitudTalento.NoSeleccionado, Motivo = "La empresa eligió a otra persona." });

        Assert.True(primero.Exito);
        Assert.Equal(TipoError.Conflicto, segundo.Error);
        using var verificacion = new ContextoPruebas(_opciones);
        Assert.Equal(EstadosSolicitudTalento.Entrevista, verificacion.SolicitudesTalento.Single().Estado);
    }

    [Fact]
    public async Task Contratar_un_perfil_ya_contratado_es_conflicto()
    {
        var (solicitudId, adminId) = SembrarSolicitudAutorizada();
        using (var db = new ContextoPruebas(_opciones))
        {
            db.PerfilesLaborales.Single().FechaContratacionUtc = DateTimeOffset.UtcNow.AddDays(-1);
            db.SaveChanges();
        }
        using var ctx = new ContextoPruebas(_opciones);

        var resultado = await Servicio(ctx).CambiarEtapaAsync(adminId, solicitudId,
            new CambiarEtapaSolicitudDto { Estado = EstadosSolicitudTalento.Contratado });

        Assert.Equal(TipoError.Conflicto, resultado.Error);
        using var verificacion = new ContextoPruebas(_opciones);
        Assert.Equal(EstadosSolicitudTalento.Autorizada, verificacion.SolicitudesTalento.Single().Estado);
    }

    [Fact]
    public async Task Contratar_mientras_otra_solicitud_se_autoriza_deja_una_sola_operacion()
    {
        var (solicitudId, adminId) = SembrarSolicitudAutorizada();
        int pendienteId;
        using (var db = new ContextoPruebas(_opciones))
        {
            var otraEmpresa = DatosPrueba.CrearEmpresa(db, db.CategoriasEmpleo.First().Id,
                "e2@concurrencia.invalid", "C-EMP-2", aprobada: true);
            var pendiente = new SolicitudTalento
            {
                EmpresaId = otraEmpresa,
                PerfilLaboralId = db.PerfilesLaborales.Single().Id,
            };
            db.SolicitudesTalento.Add(pendiente);
            db.SaveChanges();
            pendienteId = pendiente.Id;
        }

        using var ctxAutoriza = new ContextoPruebas(_opciones);
        using var ctxContrata = new ContextoPruebas(_opciones);
        // Ambos leen el estado inicial antes de que cualquiera guarde.
        _ = await ctxAutoriza.SolicitudesTalento.Include(s => s.PerfilLaboral).SingleAsync(s => s.Id == pendienteId);
        _ = await ctxContrata.SolicitudesTalento.ToListAsync();
        var contratacion = await Servicio(ctxContrata).CambiarEtapaAsync(adminId, solicitudId,
            new CambiarEtapaSolicitudDto { Estado = EstadosSolicitudTalento.Contratado });

        var autorizacion = await Servicio(ctxAutoriza).AutorizarAsync(adminId, pendienteId);

        Assert.True(contratacion.Exito);
        Assert.Equal(TipoError.Conflicto, autorizacion.Error);
        using var verificacion = new ContextoPruebas(_opciones);
        Assert.Equal(EstadosSolicitudTalento.Cerrada, verificacion.SolicitudesTalento.Single(s => s.Id == pendienteId).Estado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(51)]
    public async Task Lote_vacio_ausente_o_sobre_el_limite_se_rechaza_en_el_servicio(int? cantidad)
    {
        // El servicio no depende de la validación de modelo: repite la regla de 1 a 50 códigos.
        int usuarioEmpresa;
        using (var db = new ContextoPruebas(_opciones))
        {
            var empresaId = DatosPrueba.CrearEmpresa(db, DatosPrueba.SembrarRubros(db), "e@lote.invalid", "L-EMP-1", aprobada: true);
            usuarioEmpresa = db.UsuariosEmpresa.Single(m => m.EmpresaId == empresaId).UsuarioId;
        }
        var codigos = cantidad is null ? null! : Enumerable.Range(1, cantidad.Value).Select(CodigoTalento.Formatear).ToList();
        using var ctx = new ContextoPruebas(_opciones);

        var resultado = await Servicio(ctx).CrearAsync(usuarioEmpresa, new CrearSolicitudesTalentoDto { CodigosTalento = codigos });

        Assert.Equal(TipoError.Validacion, resultado.Error);
        Assert.Contains("entre 1 y 50", resultado.Mensaje);
        Assert.Empty(ctx.SolicitudesTalento);
    }

    private (int SolicitudId, int AdminId) SembrarSolicitudAutorizada()
    {
        using var db = new ContextoPruebas(_opciones);
        var rubro = DatosPrueba.SembrarRubros(db);
        var codigo = DatosPrueba.CrearVecinoConPerfil(db, "v@concurrencia.invalid", "Analista", "Universitaria", 2, null, null, null);
        CodigoTalento.TryParse(codigo, out var perfilId);
        var empresaId = DatosPrueba.CrearEmpresa(db, rubro, "e@concurrencia.invalid", "C-EMP-1", aprobada: true);
        var adminId = DatosPrueba.CrearUsuario(db, "a@concurrencia.invalid", "Clave2026!", tipo: "AdminOMIL", estado: "Aprobada");
        var solicitud = new SolicitudTalento
        {
            EmpresaId = empresaId,
            PerfilLaboralId = perfilId,
            Estado = EstadosSolicitudTalento.Autorizada,
        };
        db.SolicitudesTalento.Add(solicitud);
        db.SaveChanges();
        return (solicitud.Id, adminId);
    }

    private static SolicitudTalentoService Servicio(ContextoPruebas db) =>
        new(db, NullLogger<SolicitudTalentoService>.Instance, TimeProvider.System);
}
