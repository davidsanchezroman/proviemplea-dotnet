using System.ComponentModel.DataAnnotations;
using ProviEmplea.Models;
using ProviEmplea.Validation;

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
    [StringLength(500, ErrorMessage = "El motivo admite hasta 500 caracteres.")]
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
    int Id, string Run, string NombreCompleto, string? Email, string? Telefono, string Comuna,
    string EstadoValidacion, bool Activo, DateTime FechaRegistro, int CantidadComprobantes);

public record VecinoDetalleAdminDto(
    VecinoAdminDto Vecino,
    string? Direccion,
    bool TienePerfil,
    IReadOnlyList<ComprobanteDto> Comprobantes,
    IReadOnlyList<HistorialValidacionDto> Historial,
    int? ComunaId,
    bool DatosPersonalesAutorizados,
    bool InclusionAutorizada,
    bool ContactoEmpresasAutorizado,
    string? CreadoPor,
    string? RespaldoConsentimiento,
    string Acceso);

/// <summary>Cómo ingresa la persona a la plataforma, según la OMIL (T-07).</summary>
public static class AccesosCuenta
{
    /// <summary>Sin clave: la OMIL gestiona el perfil.</summary>
    public const string SinAcceso = "SinAcceso";
    /// <summary>Clave entregada por la OMIL que la persona aún no cambia.</summary>
    public const string ClaveTemporal = "ClaveTemporal";
    public const string Activo = "Activo";

    public static string De(Usuario u) =>
        u.PasswordHash is null ? SinAcceso : u.DebeCambiarClave ? ClaveTemporal : Activo;
}

/// <summary>Alta presencial de un talento por la OMIL (multipart/form-data, T-07).</summary>
public class AltaVecinoOmilDto
{
    /// <example>12.345.678-5</example>
    [Required(ErrorMessage = "El RUN es obligatorio.")]
    [Run]
    public string Run { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 150 caracteres.")]
    public string NombreCompleto { get; set; } = string.Empty;

    /// <summary>Opcional: sin correo la persona no puede ingresar y la OMIL gestiona su perfil.</summary>
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [StringLength(100, ErrorMessage = "El correo admite hasta 100 caracteres.")]
    public string? Email { get; set; }

    [Phone(ErrorMessage = "El teléfono no es válido.")]
    [StringLength(20, ErrorMessage = "El teléfono admite hasta 20 caracteres.")]
    public string? Telefono { get; set; }

    [StringLength(250, ErrorMessage = "La dirección admite hasta 250 caracteres.")]
    public string? Direccion { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Debe indicar una comuna.")]
    public int ComunaId { get; set; }

    /// <summary>Comprobante de residencia: PDF, PNG o JPG de hasta 5 MB.</summary>
    [Required(ErrorMessage = "Debe adjuntar el comprobante de residencia.")]
    public IFormFile Comprobante { get; set; } = null!;

    /// <summary>La persona firmó la autorización de tratamiento de datos.</summary>
    [Range(typeof(bool), "true", "true", ErrorMessage = "La persona debe autorizar el tratamiento de sus datos para crear la cuenta.")]
    public bool AceptaTratamientoDatos { get; set; }

    /// <summary>Opcional y separada: la persona autorizó el dato de inclusión (Ley 21.015).</summary>
    public bool AceptaInclusion { get; set; }

    /// <summary>Opcional y separada: la persona autorizó entregar su contacto a las empresas derivadas.</summary>
    public bool AceptaContactoEmpresas { get; set; }

    /// <summary>Dónde quedó archivado el documento firmado.</summary>
    /// <example>Folio 123, carpeta de atención presencial</example>
    [Required(ErrorMessage = "Indica dónde quedó el documento firmado.")]
    [StringLength(200, MinimumLength = 5, ErrorMessage = "El respaldo debe tener entre 5 y 200 caracteres.")]
    public string RespaldoConsentimiento { get; set; } = string.Empty;
}

/// <summary>Decisión firmada en la oficina sobre compartir el contacto con empresas derivadas.</summary>
public sealed record AutorizacionContactoPresencialDto
{
    /// <summary>True autoriza; false retira la autorización.</summary>
    [Required(ErrorMessage = "Falta indicar si la persona autoriza o retira la autorización.")]
    public required bool Acepta { get; init; }

    /// <summary>Dónde quedó archivado el documento firmado.</summary>
    /// <example>Folio 123, carpeta de atención presencial</example>
    [Required(ErrorMessage = "Indica dónde quedó el documento firmado.")]
    [StringLength(200, MinimumLength = 5, ErrorMessage = "El respaldo debe tener entre 5 y 200 caracteres.")]
    public required string Respaldo { get; init; }
}

/// <summary>Cuenta creada o habilitada por la OMIL. La clave temporal solo se entrega en esta respuesta.</summary>
public record AccesoEntregadoDto(int Id, string? Email, string? ClaveTemporal);

public record EmpresaAdminDto(
    int Id, string RutEmpresa, string RazonSocial, string Rubro, string? TipoEmpresa, string? DominioCorreo,
    string Administrador, string EmailAdministrador, string EstadoValidacion, DateTime FechaRegistroUtc, int CantidadUsuarios);

public record EmpresaDetalleAdminDto(
    EmpresaAdminDto Empresa,
    string? Beneficios,
    IReadOnlyList<UsuarioEmpresaAdminDto> Usuarios,
    IReadOnlyList<HistorialValidacionDto> Historial,
    int SectorIndustrialId,
    string? ResenaEmpresa,
    string? ModalidadContratacion,
    string? Telefono,
    string? CreadoPor);

/// <summary>Usuario de una empresa visto por la OMIL: suma quién lo creó y cómo ingresa (T-07).</summary>
public record UsuarioEmpresaAdminDto(
    int UsuarioId, string NombreCompleto, string Email, string Rol, bool Activo, DateTime FechaAltaUtc,
    string? CreadoPor, string? RespaldoConsentimiento, string Acceso);
