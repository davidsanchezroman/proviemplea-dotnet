using System.ComponentModel.DataAnnotations;
using ProviEmplea.Validation;

namespace ProviEmplea.DTOs;

/// <summary>Textos y versiones de consentimiento configurados para el enrolamiento.</summary>
public sealed record PoliticaPrivacidadDto(
    bool EsProvisional,
    string Version,
    string UrlPolitica,
    string TextoConsentimientoDatos,
    string TextoConsentimientoInclusion,
    string TextoConsentimientoContacto,
    int DiasInactividadMuestra,
    bool RetencionAutomaticaHabilitada);

/// <summary>Una decision de consentimiento recibida por la API.</summary>
public sealed record CambiarConsentimientoDto(bool Acepta);

/// <summary>Estado vigente de los consentimientos del usuario autenticado.</summary>
public sealed record EstadoConsentimientoDto(
    string Tipo,
    bool Aceptado,
    string Version,
    DateTimeOffset FechaUtc);

/// <summary>Decision historica de consentimiento con el documento y el origen registrados.</summary>
public sealed record ConsentimientoHistorialDto(
    string Tipo,
    bool Aceptado,
    string Version,
    string UrlDocumento,
    string TextoConsentimiento,
    DateTimeOffset FechaUtc,
    string Origen);

/// <summary>Solicitud de exportacion de los datos propios registrados en ProviEmplea.</summary>
public sealed record ExportacionTitularDto(
    DatosTitularDto DatosPersonales,
    EmpresaTitularDto? Empresa,
    PerfilProfesionalRespuestaDto? Perfil,
    IReadOnlyList<AntecedenteEducacionalRespuestaDto> Estudios,
    IReadOnlyList<ExperienciaLaboralRespuestaDto> Experiencias,
    IReadOnlyList<CursoComplementarioRespuestaDto> CursosComplementarios,
    IReadOnlyList<EstadoConsentimientoDto> Consentimientos);

/// <summary>Datos personales propios que el titular puede consultar y corregir.</summary>
public sealed record DatosTitularDto(
    int Id,
    string TipoUsuario,
    string Run,
    string NombreCompleto,
    string? Email,
    string? Telefono,
    string? Direccion,
    int? ComunaId,
    DateTimeOffset FechaRegistroUtc);

/// <summary>Datos corporativos asociados a la cuenta propia exportada.</summary>
public sealed record EmpresaTitularDto(
    string RutEmpresa,
    string RazonSocial,
    string Rubro,
    string? TipoEmpresa,
    string? Beneficios,
    string RolEnEmpresa,
    string? ResenaEmpresa,
    string? ModalidadContratacion);

/// <summary>Campos personales que el titular autenticado puede corregir en su cuenta.</summary>
public sealed record ActualizarDatosTitularDto
{
    [Required(ErrorMessage = "El RUN es obligatorio."), Run]
    public required string Run { get; init; }

    [Required(ErrorMessage = "El nombre es obligatorio."), StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 150 caracteres.")]
    public required string NombreCompleto { get; init; }

    [Required(ErrorMessage = "El correo es obligatorio."), EmailAddress(ErrorMessage = "El correo no es válido."), StringLength(100, ErrorMessage = "El correo admite hasta 100 caracteres.")]
    public required string Email { get; init; }

    [Phone(ErrorMessage = "El teléfono no es válido."), StringLength(20, ErrorMessage = "El teléfono admite hasta 20 caracteres.")]
    public string? Telefono { get; init; }

    [StringLength(250, ErrorMessage = "La dirección admite hasta 250 caracteres.")]
    public string? Direccion { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "La comuna indicada no es válida.")]
    public int ComunaId { get; init; }
}

/// <summary>
/// Rectificación que la OMIL hace a pedido del vecino (T-06). Lista blanca: sin consentimientos ni
/// estado; esos los cambia solo el titular o la validación OMIL. Cambiar el RUN o el correo (con el
/// que inicia sesión) exige un motivo.
/// </summary>
public sealed record RectificarVecinoDto
{
    /// <summary>Null (o ausente) lo deja igual.</summary>
    [Run]
    public string? Run { get; init; }

    /// <summary>Null (o ausente) lo deja igual.</summary>
    [EmailAddress(ErrorMessage = "El correo no es válido."), StringLength(100, ErrorMessage = "El correo admite hasta 100 caracteres.")]
    public string? Email { get; init; }

    /// <summary>Obligatorio (10 caracteres o más) si cambia el RUN o el correo; queda en el historial de la ficha.</summary>
    [StringLength(400, ErrorMessage = "El motivo admite hasta 400 caracteres.")]
    public string? Motivo { get; init; }

    [Required(ErrorMessage = "El nombre es obligatorio."), StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 150 caracteres.")]
    public required string NombreCompleto { get; init; }

    [Phone(ErrorMessage = "El teléfono no es válido."), StringLength(20, ErrorMessage = "El teléfono admite hasta 20 caracteres.")]
    public string? Telefono { get; init; }

    [StringLength(250, ErrorMessage = "La dirección admite hasta 250 caracteres.")]
    public string? Direccion { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = "La comuna indicada no es válida.")]
    public int ComunaId { get; init; }
}

/// <summary>Solicitud recibida para anonimizar la cuenta y sus datos vinculables.</summary>
public sealed record SolicitudAnonimizacionDto(
    int Id,
    string Estado,
    DateTimeOffset FechaSolicitudUtc);

/// <summary>Solicitud de anonimización pendiente para revisión OMIL.</summary>
public sealed record SolicitudAnonimizacionAdminDto(
    int Id,
    int UsuarioId,
    string TipoUsuario,
    string Estado,
    DateTimeOffset FechaSolicitudUtc);

/// <summary>Resolución administrativa de una solicitud de anonimización.</summary>
public sealed record ResolverAnonimizacionDto(
    bool Completar,
    [param: Required(ErrorMessage = "El motivo es obligatorio."), StringLength(500, MinimumLength = 10, ErrorMessage = "El motivo debe tener entre 10 y 500 caracteres.")] string Motivo);
