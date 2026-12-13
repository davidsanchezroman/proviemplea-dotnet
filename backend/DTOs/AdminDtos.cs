using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.DTOs;

/// <summary>Decisión de la OMIL sobre una cuenta. El motivo es obligatorio al rechazar.</summary>
public class CambiarEstadoDto : IValidatableObject
{
    /// <example>Aprobada</example>
    [Required(ErrorMessage = "El estado es obligatorio.")]
    [AllowedValues("Aprobada", "Rechazada", ErrorMessage = "Estado no válido. Use: Aprobada o Rechazada.")]
    public string Estado { get; set; } = string.Empty;

    /// <summary>Motivo del rechazo (mínimo 10 caracteres). Se informa al usuario.</summary>
    /// <example>El comprobante no corresponde a una dirección de Providencia.</example>
    [StringLength(500)]
    public string? Motivo { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Estado == "Rechazada" && (Motivo?.Trim().Length ?? 0) < 10)
            yield return new ValidationResult("Al rechazar debe indicar un motivo de al menos 10 caracteres.", [nameof(Motivo)]);
    }
}

public record ComprobanteDto(int Id, string NombreArchivoOriginal, string TipoContenido, int TamanoBytes, DateTime FechaCargaUtc);

public record HistorialValidacionDto(string EstadoNuevo, string? Motivo, string Admin, DateTime FechaUtc);

/// <summary>Fila del listado de vecinos para la OMIL (sí incluye datos personales: la OMIL es la intermediaria).</summary>
public record VecinoAdminDto(
    int Id, string Run, string NombreCompleto, string Email, string? Telefono, string Comuna,
    string EstadoValidacion, bool Activo, DateTime FechaRegistro, int CantidadComprobantes);

public record VecinoDetalleAdminDto(
    VecinoAdminDto Vecino,
    string? Direccion,
    bool TienePerfil,
    IReadOnlyList<ComprobanteDto> Comprobantes,
    IReadOnlyList<HistorialValidacionDto> Historial,
    int? ComunaId,
    bool DatosPersonalesAutorizados,
    bool InclusionAutorizada);

public record EmpresaAdminDto(
    int Id, string RutEmpresa, string RazonSocial, string Rubro, string? TipoEmpresa, string? DominioCorreo,
    string Administrador, string EmailAdministrador, string EstadoValidacion, DateTime FechaRegistroUtc, int CantidadUsuarios);

public record EmpresaDetalleAdminDto(
    EmpresaAdminDto Empresa,
    string? Beneficios,
    IReadOnlyList<MiembroEmpresaDto> Usuarios,
    IReadOnlyList<HistorialValidacionDto> Historial,
    int SectorIndustrialId,
    string? ResenaEmpresa,
    string? ModalidadContratacion,
    string? Telefono);
