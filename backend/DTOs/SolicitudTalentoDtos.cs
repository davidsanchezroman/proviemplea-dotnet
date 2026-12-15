using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.DTOs;

/// <summary>Solicita a la OMIL información de uno o más talentos de la vitrina.</summary>
public sealed record CrearSolicitudesTalentoDto
{
    /// <summary>Códigos TAL visibles en la vitrina. Se aceptan entre 1 y 50.</summary>
    [MinLength(1, ErrorMessage = "Incluye entre 1 y 50 códigos de talento."), MaxLength(50, ErrorMessage = "Incluye entre 1 y 50 códigos de talento.")]
    public List<string>? CodigosTalento { get; init; }

    /// <summary>Solicitudes individuales con cargo de referencia y mensaje opcionales.</summary>
    [MinLength(1, ErrorMessage = "Incluye entre 1 y 50 solicitudes."), MaxLength(50, ErrorMessage = "Incluye entre 1 y 50 solicitudes.")]
    public List<SolicitudIntermediacionEmpresaItemDto>? Solicitudes { get; init; }
}

/// <summary>Confirmación de una solicitud de información registrada para la OMIL.</summary>
public sealed record SolicitudTalentoDto(
    int Id,
    string CodigoTalento,
    string Estado,
    bool ProcesoActivo,
    DateTimeOffset FechaSolicitudUtc,
    string? CargoReferencia,
    DateTimeOffset FechaUltimaActualizacionUtc);

/// <summary>Resultado de iniciar la gestión OMIL de una solicitud de talento.</summary>
public sealed record SolicitudTalentoAutorizadaDto(
    int Id,
    string CodigoTalento,
    string Estado,
    bool ProcesoActivo,
    DateTimeOffset FechaAutorizacionUtc);

/// <summary>Solicitud pendiente presentada a la OMIL, sin datos personales del talento.</summary>
public sealed record SolicitudTalentoAdminDto(
    int Id,
    string CodigoTalento,
    string RazonSocialEmpresa,
    string Estado,
    DateTimeOffset FechaSolicitudUtc);
