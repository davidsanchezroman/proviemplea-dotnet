namespace ProviEmplea.DTOs;

/// <summary>
/// Métricas de empleabilidad (RF_08). Las solicitudes se cuentan por su estado actual.
/// <para>TasaContratacion = Contratado / procesos finalizados, sin contar los cierres automáticos
/// por contratación en otra solicitud (null si no hay finalizados).</para>
/// <para>ContratadosLey21015 es null cuando la cifra está entre 1 y 4, para no permitir
/// reconocer a las personas (dato de salud).</para>
/// </summary>
public sealed record EstadisticasEmpleabilidadDto(
    int TalentosEnVitrina,
    int VecinosAprobados,
    int EmpresasAprobadas,
    int SolicitudesTotales,
    IReadOnlyDictionary<string, int> SolicitudesPorEstado,
    int Contratados,
    double? TasaContratacion,
    double? DiasPromedioSolicitudAContratacion,
    int? ContratadosLey21015,
    DateTimeOffset GeneradoUtc);
