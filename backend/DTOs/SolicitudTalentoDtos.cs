using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.DTOs;

/// <summary>Solicita a la OMIL información de uno o más talentos de la vitrina.</summary>
public sealed record CrearSolicitudesTalentoDto
{
    /// <summary>Códigos TAL visibles en la vitrina. Se aceptan entre 1 y 50.</summary>
    [Required, MinLength(1), MaxLength(50)]
    public required List<string> CodigosTalento { get; init; }
}

/// <summary>Confirmación de una solicitud de información registrada para la OMIL.</summary>
public sealed record SolicitudTalentoDto(
    int Id,
    string CodigoTalento,
    string Estado,
    bool ProcesoActivo,
    DateTimeOffset FechaSolicitudUtc);

/// <summary>Resultado de autorizar la liberación de contacto a la empresa solicitante.</summary>
public sealed record SolicitudTalentoAutorizadaDto(
    int Id,
    string CodigoTalento,
    string Estado,
    bool ProcesoActivo,
    DateTimeOffset FechaAutorizacionUtc);

/// <summary>Datos de contacto visibles para la empresa tras la autorización de la OMIL.</summary>
public sealed record ContactoTalentoDto(
    string CodigoTalento,
    string NombreCompleto,
    string Email,
    string? Telefono);
