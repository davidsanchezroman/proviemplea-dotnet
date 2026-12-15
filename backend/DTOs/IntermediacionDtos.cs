using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.DTOs;

/// <summary>Datos asociados a un talento seleccionado por una empresa.</summary>
public sealed record SolicitudIntermediacionEmpresaItemDto
{
    [Required(ErrorMessage = "El código del talento es obligatorio."), StringLength(20, MinimumLength = 6, ErrorMessage = "El código del talento debe tener entre 6 y 20 caracteres.")]
    public required string CodigoTalento { get; init; }

    [StringLength(150, ErrorMessage = "El cargo de referencia admite hasta 150 caracteres.")]
    public string? CargoReferencia { get; init; }

    [StringLength(1000, ErrorMessage = "El mensaje admite hasta 1.000 caracteres.")]
    public string? MensajeEmpresa { get; init; }
}

/// <summary>Solicita a la OMIL intermediar uno o más talentos seleccionados.</summary>
public sealed record CrearIntermediacionesEmpresaDto
{
    [Required(ErrorMessage = "Incluye entre 1 y 50 solicitudes."), MinLength(1, ErrorMessage = "Incluye entre 1 y 50 solicitudes."), MaxLength(50, ErrorMessage = "Incluye entre 1 y 50 solicitudes.")]
    public required List<SolicitudIntermediacionEmpresaItemDto> Solicitudes { get; init; }
}

/// <summary>Confirmación de una solicitud de intermediación creada por la empresa.</summary>
public sealed record IntermediacionEmpresaDto(
    int Id,
    string CodigoTalento,
    string? CargoReferencia,
    string Estado,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaActualizacion,
    string? EtapaEmpresa = null,
    int MensajesNoLeidos = 0,
    bool ContactoDisponible = false);

/// <summary>Contacto del talento que la OMIL compartió con la empresa derivada. Sin RUN ni dirección.</summary>
public sealed record ContactoTalentoDto(
    string NombreCompleto,
    string? Email,
    string? Telefono);

/// <summary>Resumen de una solicitud en la bandeja OMIL, sin PII del talento.</summary>
public sealed record IntermediacionOmilResumenDto(
    int Id,
    string CodigoTalento,
    string RazonSocialEmpresa,
    string? CargoReferencia,
    string Estado,
    bool? InclusionLey21015,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaActualizacion,
    int EmpresaId,
    string? EtapaEmpresa,
    int MensajesNoLeidos,
    bool DescartadoPorEmpresa);

/// <summary>Empresa con casos en la bandeja, para el filtro OMIL (T-08). Sin datos de personas.</summary>
public sealed record EmpresaFiltroOmilDto(int Id, string RazonSocial, string RutEmpresa);

/// <summary>Indicadores generales de solicitudes de intermediación OMIL.</summary>
public sealed record IntermediacionKpisDto(
    int TotalNuevas,
    int NuevasConAlertaSla48h,
    int EnGestion,
    int Derivadas,
    int ColocadasMes);

/// <summary>Página de solicitudes y KPIs de la bandeja de intermediación OMIL.</summary>
public sealed record IntermediacionOmilPaginaDto(
    PaginaDto<IntermediacionOmilResumenDto> Solicitudes,
    IntermediacionKpisDto Kpis);

/// <summary>Confirmación de un cambio de estado en la bandeja OMIL.</summary>
public sealed record IntermediacionEstadoActualizadoDto(
    int Id,
    string Estado,
    int? IdEjecutivoOmilAsignado,
    bool ProcesoActivo,
    DateTimeOffset FechaUltimaActualizacion);

/// <summary>Datos personales del talento visibles exclusivamente para el ejecutivo OMIL.</summary>
public sealed record TalentoIntermediacionPiiDto(
    int Id,
    string Run,
    string NombreCompleto,
    string? Email,
    string? Telefono);

/// <summary>Contacto corporativo de la empresa para la gestión OMIL.</summary>
public sealed record EmpresaContactoIntermediacionDto(
    string RutEmpresa,
    string RazonSocial,
    string NombreContacto,
    string Email,
    string? Telefono);

/// <summary>Evento cronológico de la bitácora de intermediación.</summary>
public sealed record BitacoraIntermediacionDto(
    long Id,
    int ActorUsuarioId,
    string ActorNombre,
    string ActorRol,
    string TipoAccion,
    string? EstadoAnterior,
    string? EstadoNuevo,
    string Observacion,
    string? ObservacionTalento,
    DateTimeOffset FechaRegistro);

/// <summary>Detalle completo de una solicitud para la gestión interna OMIL.</summary>
public sealed record IntermediacionDetalleOmilDto(
    int Id,
    string Estado,
    string? EtapaEmpresa,
    string? CargoReferencia,
    string? MensajeEmpresa,
    string? MotivoCierre,
    int? IdEjecutivoOmilAsignado,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaActualizacion,
    TalentoIntermediacionPiiDto Talento,
    TalentoDto? CvCiego,
    EmpresaContactoIntermediacionDto Empresa,
    IReadOnlyList<BitacoraIntermediacionDto> Bitacora,
    bool ContactoAutorizado,
    DateTimeOffset? ContactoCompartidoUtc,
    string? ContactoCompartidoPor);

/// <summary>Resumen de un proceso de intermediación visible a su propio talento.</summary>
public sealed record IntermediacionTalentoResumenDto(
    int Id,
    string CodigoTalento,
    string RazonSocialEmpresa,
    string? CargoReferencia,
    string Estado,
    bool ProcesoActivo,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaActualizacion);

/// <summary>Evento seguro para el titular, sin observaciones internas de la bitácora OMIL.</summary>
public sealed record IntermediacionTalentoEventoDto(
    long Id,
    string Tipo,
    string Titulo,
    string Mensaje,
    DateTimeOffset FechaUtc);

/// <summary>Detalle de un proceso y su historial explícitamente visible al titular.</summary>
public sealed record IntermediacionTalentoDetalleDto(
    int Id,
    string CodigoTalento,
    string RazonSocialEmpresa,
    string? CargoReferencia,
    string Estado,
    bool ProcesoActivo,
    DateTimeOffset FechaCreacion,
    DateTimeOffset FechaUltimaActualizacion,
    IReadOnlyList<IntermediacionTalentoEventoDto> Timeline);

/// <summary>Aviso de intermediación dirigido al titular autenticado.</summary>
public sealed record NotificacionTalentoDto(
    long Id,
    int IdSolicitud,
    string CodigoTalento,
    string RazonSocialEmpresa,
    string? CargoReferencia,
    string Tipo,
    string Titulo,
    string Mensaje,
    DateTimeOffset FechaUtc,
    bool Leida,
    DateTimeOffset? FechaLecturaUtc);

/// <summary>Página de avisos del talento y contador de elementos no leídos.</summary>
public sealed record NotificacionesTalentoPaginaDto(
    int TotalNoLeidas,
    PaginaDto<NotificacionTalentoDto> Notificaciones);

/// <summary>Cambio solicitado al estado de una intermediación OMIL.</summary>
public sealed record CambiarEstadoIntermediacionDto : IValidatableObject
{
    [Required(ErrorMessage = "El estado es obligatorio.")]
    [AllowedValues("NuevaSolicitud", "EnGestion", "DerivadoEmpresa", "Colocado", "CerradoSinColocacion", ErrorMessage = "Estado no válido.")]
    public required string Estado { get; init; }

    [Required(ErrorMessage = "La observación es obligatoria."), StringLength(1500, MinimumLength = 3, ErrorMessage = "La observación debe tener entre 3 y 1.500 caracteres.")]
    public required string Observacion { get; init; }

    [StringLength(500, ErrorMessage = "El motivo de cierre admite hasta 500 caracteres.")]
    public string? MotivoCierre { get; init; }

    /// <summary>Al derivar, entrega a la empresa el nombre, correo y teléfono. Exige la autorización del talento.</summary>
    public bool CompartirContacto { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CompartirContacto && Estado != "DerivadoEmpresa")
            yield return new ValidationResult(
                "El contacto solo se comparte al derivar el caso a la empresa.",
                [nameof(CompartirContacto)]);
        if (Estado == "CerradoSinColocacion" && (MotivoCierre?.Trim().Length ?? 0) < 10)
            yield return new ValidationResult(
                "Al cerrar sin colocación debe indicar un motivo de al menos 10 caracteres.",
                [nameof(MotivoCierre)]);
    }
}

/// <summary>Avance que la empresa registra en un caso derivado (T-04). NoSeleccionado cierra el caso.</summary>
public sealed record CambiarEtapaEmpresaDto : IValidatableObject
{
    public const string NoSeleccionado = "NoSeleccionado";

    [Required(ErrorMessage = "La etapa es obligatoria.")]
    [AllowedValues("Contactado", "Entrevista", "Seleccionado", NoSeleccionado, ErrorMessage = "Etapa no válida.")]
    public required string Etapa { get; init; }

    [StringLength(500, ErrorMessage = "El motivo admite hasta 500 caracteres.")]
    public string? MotivoCierre { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Etapa == NoSeleccionado && (MotivoCierre?.Trim().Length ?? 0) < 10)
            yield return new ValidationResult(
                "Al descartar al talento indica un motivo de al menos 10 caracteres.",
                [nameof(MotivoCierre)]);
    }
}

/// <summary>Nota privada de la empresa sobre un caso (T-04).</summary>
// ponytail: sin DetectorPii porque solo la lee la propia empresa (no la OMIL, el vecino ni la vitrina).
// Si las notas llegan a compartirse con la OMIL, pasarlas por DetectorPii.
public sealed record CrearNotaInternaDto : IValidatableObject
{
    [Required(ErrorMessage = "La nota es obligatoria."), StringLength(1000, ErrorMessage = "La nota admite hasta 1.000 caracteres.")]
    public required string Texto { get; init; }

    // Se guarda recortado: el mínimo vale sobre el texto sin espacios (como el CHECK de V23).
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if ((Texto?.Trim().Length ?? 0) < 3)
            yield return new ValidationResult("Escribe una nota de al menos 3 caracteres.", [nameof(Texto)]);
    }
}

/// <summary>Mensaje entre la empresa y la OMIL (T-05). Sin nombre del remitente: basta el rol.</summary>
public sealed record MensajeIntermediacionDto(
    long Id, string RolRemitente, string Contenido, DateTimeOffset FechaEnvioUtc, DateTimeOffset? LeidoUtc);

public sealed record EnviarMensajeIntermediacionDto : IValidatableObject
{
    [Required(ErrorMessage = "El mensaje es obligatorio."), StringLength(2000, ErrorMessage = "El mensaje admite hasta 2.000 caracteres.")]
    public required string Contenido { get; init; }

    // Se guarda recortado: el mínimo vale sobre el texto sin espacios (como el CHECK de V24).
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if ((Contenido?.Trim().Length ?? 0) < 2)
            yield return new ValidationResult("Escribe un mensaje de al menos 2 caracteres.", [nameof(Contenido)]);
    }
}

public sealed record NotaInternaDto(int Id, string Texto, string AutorNombre, DateTimeOffset FechaUtc);

/// <summary>Nota de gestión OMIL asociada a una llamada, correo, WhatsApp u otra acción.</summary>
public sealed record AgregarBitacoraIntermediacionDto
{
    [Required(ErrorMessage = "El tipo de acción es obligatorio.")]
    [AllowedValues("Llamada", "Correo", "WhatsApp", "Otro", ErrorMessage = "Tipo de acción no válido. Use: Llamada, Correo, WhatsApp u Otro.")]
    public required string TipoAccion { get; init; }

    [Required(ErrorMessage = "La observación es obligatoria."), StringLength(1500, MinimumLength = 3, ErrorMessage = "La observación debe tener entre 3 y 1.500 caracteres.")]
    public required string Observacion { get; init; }

    /// <summary>Texto separado de la nota interna que se enviará al talento si se completa.</summary>
    [StringLength(1000, MinimumLength = 3, ErrorMessage = "El mensaje al talento debe tener entre 3 y 1.000 caracteres.")]
    public string? MensajeTalento { get; init; }
}
