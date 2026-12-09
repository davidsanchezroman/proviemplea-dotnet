namespace ProviEmplea.DTOs;

/// <summary>
/// Métricas de empleabilidad (RF_08). Las solicitudes se cuentan por su estado actual.
/// <para>TasaContratacion = Colocado / procesos finalizados, sin contar los cierres automáticos
/// por colocación en otra solicitud (null si no hay finalizados).</para>
/// <para>ContratadosLey21015 es null cuando la cifra está entre 1 y 4, para no permitir
/// reconocer a las personas (dato de salud).</para>
/// <para>Desde/Hasta (opcionales, días UTC) acotan las cifras de solicitudes a las creadas en el
/// rango; talentos en vitrina y cuentas aprobadas son siempre el total actual (T-09).</para>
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
    DateTimeOffset GeneradoUtc,
    DateOnly? Desde = null,
    DateOnly? Hasta = null,
    IReadOnlyList<ConteoDto>? CarrerasMasSolicitadas = null,
    IReadOnlyList<ConteoDto>? CompetenciasMasSolicitadas = null,
    double? DiasPromedioPrimeraGestion = null);

/// <summary>Nombre y cantidad para los rankings de estadísticas.</summary>
public sealed record ConteoDto(string Nombre, int Cantidad);
