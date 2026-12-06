using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

/// <summary>
/// Métricas de empleabilidad para la OMIL (PB_16, RF_08). Solo conteos agregados: ningún dato
/// identifica a un vecino. La cifra de contratados acogidos a la Ley 21.015 (dato de salud) se
/// oculta cuando es tan baja que permitiría reconocer a las personas.
/// </summary>
public sealed class EstadisticasService : IEstadisticasService
{
    /// <summary>Cifras de 1 a este valor se informan como null (supresión de celdas pequeñas).</summary>
    public const int UmbralSupresion = 4;

    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _reloj;

    public EstadisticasService(ApplicationDbContext db, TimeProvider reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    public async Task<EstadisticasEmpleabilidadDto> ObtenerAsync(CancellationToken ct = default)
    {
        var talentosEnVitrina = await _db.Vitrina.CountAsync(ct);
        var vecinosAprobados = await _db.Usuarios.CountAsync(u =>
            u.TipoUsuario == Roles.Vecino && u.Activo && u.EstadoValidacion == EstadosValidacion.Aprobada, ct);
        var empresasAprobadas = await _db.Empresas.CountAsync(e =>
            e.EstadoValidacion == EstadosValidacion.Aprobada, ct);

        var conteos = await _db.SolicitudesTalento
            .GroupBy(s => s.Estado)
            .Select(g => new { Estado = g.Key, Cantidad = g.Count() })
            .ToListAsync(ct);
        var porEstado = EstadosSolicitudTalento.Todos.ToDictionary(
            e => e, e => conteos.Where(c => c.Estado == e).Sum(c => c.Cantidad));
        var total = porEstado.Values.Sum();
        var contratados = porEstado[EstadosSolicitudTalento.Colocado];
        // Al colocar, las demás solicitudes activas del perfil se cierran solas: no son procesos
        // fallidos y no cuentan en el denominador de la tasa.
        var cierresAutomaticos = await _db.SolicitudesTalento.CountAsync(s =>
            s.Estado == EstadosSolicitudTalento.CerradoSinColocacion
            && s.MotivoCierre == IntermediacionService.MotivoCierrePorColocacion, ct);
        var finalizadas = porEstado[EstadosSolicitudTalento.Colocado]
            + porEstado[EstadosSolicitudTalento.CerradoSinColocacion] - cierresAutomaticos;

        // Días desde la solicitud hasta que la OMIL registró la colocación (según la bitácora).
        var tiempos = await _db.BitacoraIntermediacion
            .Where(b => b.EstadoNuevo == EstadosSolicitudTalento.Colocado)
            .Select(b => new { FechaUtc = b.FechaRegistro, b.Solicitud.FechaSolicitudUtc })
            .ToListAsync(ct);
        double? diasPromedio = tiempos.Count == 0
            ? null
            : Math.Round(tiempos.Average(t => (t.FechaUtc - t.FechaSolicitudUtc).TotalDays), 1, MidpointRounding.AwayFromZero);

        // Ley 21.015: solo cuenta a quien mantiene vigente el consentimiento de inclusión laboral.
        var contratadosLey = await _db.SolicitudesTalento
            .Where(s => s.Estado == EstadosSolicitudTalento.Colocado
                && s.PerfilLaboral.DiscapacidadLey21015 == true
                && s.PerfilLaboral.Usuario.Activo
                && _db.Consentimientos
                    .Where(c => c.UsuarioId == s.PerfilLaboral.UsuarioId && c.Tipo == TiposConsentimiento.InclusionLaboral)
                    .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                    .Select(c => c.Aceptado)
                    .FirstOrDefault())
            .Select(s => s.PerfilLaboralId)
            .Distinct()
            .CountAsync(ct);

        return new EstadisticasEmpleabilidadDto(
            talentosEnVitrina,
            vecinosAprobados,
            empresasAprobadas,
            total,
            porEstado,
            contratados,
            finalizadas == 0 ? null : Math.Round(contratados / (double)finalizadas, 4, MidpointRounding.AwayFromZero),
            diasPromedio,
            Suprimir(contratadosLey),
            _reloj.GetUtcNow());
    }

    /// <summary>0 se informa tal cual; de 1 a <see cref="UmbralSupresion"/> se oculta (null).</summary>
    public static int? Suprimir(int cantidad) =>
        cantidad is > 0 and <= UmbralSupresion ? null : cantidad;
}
