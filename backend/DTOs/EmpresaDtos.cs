using System.ComponentModel.DataAnnotations;
using ProviEmplea.Validation;

namespace ProviEmplea.DTOs;

/// <summary>Datos de una empresa nueva y de su representante (queda como Administrador de la cuenta).</summary>
public abstract class EmpresaNuevaDto
{
    // --- Representante ---
    /// <example>15.432.876-9</example>
    [Required(ErrorMessage = "El RUN del representante es obligatorio.")]
    [Run]
    public string Run { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre del representante es obligatorio.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 150 caracteres.")]
    public string NombreCompleto { get; set; } = string.Empty;

    /// <example>rrhh@andes.cl</example>
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [CorreoCorporativo]
    [StringLength(100, ErrorMessage = "El correo admite hasta 100 caracteres.")]
    public string Email { get; set; } = string.Empty;

    [Phone(ErrorMessage = "El teléfono no es válido.")]
    [StringLength(20, ErrorMessage = "El teléfono admite hasta 20 caracteres.")]
    public string? Telefono { get; set; }

    // --- Empresa ---
    /// <example>76.123.456-0</example>
    [Required(ErrorMessage = "El RUT de la empresa es obligatorio.")]
    [RutEmpresa]
    public string RutEmpresa { get; set; } = string.Empty;

    [Required(ErrorMessage = "La razón social es obligatoria.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "La razón social debe tener entre 2 y 150 caracteres.")]
    public string RazonSocial { get; set; } = string.Empty;

    /// <summary>Id del rubro (GET /api/rubros).</summary>
    [Range(1, int.MaxValue, ErrorMessage = "Debe indicar el rubro.")]
    public int SectorIndustrialId { get; set; }

    /// <summary>Comuna de la empresa (GET /api/comunas).</summary>
    [Range(1, int.MaxValue, ErrorMessage = "Debe indicar la comuna.")]
    public int ComunaId { get; set; }

    /// <example>Mediana</example>
    [Required(ErrorMessage = "El tipo de empresa es obligatorio.")]
    [AllowedValues("Micro", "Pequeña", "Mediana", "Grande", "Sin fines de lucro", "Pública",
        ErrorMessage = "Tipo no válido. Use: Micro, Pequeña, Mediana, Grande, Sin fines de lucro o Pública.")]
    public string TipoEmpresa { get; set; } = string.Empty;

    /// <example>Seguro complementario, horario flexible</example>
    [StringLength(500, ErrorMessage = "Los beneficios admiten hasta 500 caracteres.")]
    public string? Beneficios { get; set; }
}

/// <summary>Registro en línea de una empresa y su representante.</summary>
public class RegistroEmpresaDto : EmpresaNuevaDto
{
    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "La contraseña debe tener entre 8 y 128 caracteres.")]
    public string Password { get; set; } = string.Empty;

    /// <summary>Aceptación explícita de la finalidad de tratamiento mostrada por la API.</summary>
    public bool AceptaTratamientoDatos { get; set; }
}

/// <summary>Alta presencial de una empresa y su primer administrador por la OMIL (T-07). La clave la genera el sistema.</summary>
public class AltaEmpresaOmilDto : EmpresaNuevaDto
{
    /// <summary>El representante firmó la autorización de tratamiento de datos.</summary>
    [Range(typeof(bool), "true", "true", ErrorMessage = "El representante debe autorizar el tratamiento de sus datos para crear la cuenta.")]
    public bool AceptaTratamientoDatos { get; set; }

    /// <summary>Dónde quedó archivado el documento firmado.</summary>
    /// <example>Folio 123, carpeta de atención presencial</example>
    [Required(ErrorMessage = "Indica dónde quedó el documento firmado.")]
    [StringLength(200, MinimumLength = 5, ErrorMessage = "El respaldo debe tener entre 5 y 200 caracteres.")]
    public string RespaldoConsentimiento { get; set; } = string.Empty;
}

public record RegistroEmpresaRespuestaDto(int EmpresaId, int UsuarioId, string RazonSocial, string EstadoValidacion, string Mensaje);

/// <summary>Datos editables del perfil corporativo. El RUT no se modifica.</summary>
public class ActualizarEmpresaDto
{
    [Required(ErrorMessage = "La razón social es obligatoria.")]
    [StringLength(150, MinimumLength = 2, ErrorMessage = "La razón social debe tener entre 2 y 150 caracteres.")]
    public string RazonSocial { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Debe indicar el rubro.")]
    public int SectorIndustrialId { get; set; }

    [Required(ErrorMessage = "El tipo de empresa es obligatorio.")]
    [AllowedValues("Micro", "Pequeña", "Mediana", "Grande", "Sin fines de lucro", "Pública",
        ErrorMessage = "Tipo no válido. Use: Micro, Pequeña, Mediana, Grande, Sin fines de lucro o Pública.")]
    public string TipoEmpresa { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Los beneficios admiten hasta 500 caracteres.")]
    public string? Beneficios { get; set; }

    [StringLength(1000, ErrorMessage = "La reseña admite hasta 1.000 caracteres.")]
    public string? ResenaEmpresa { get; set; }

    [AllowedValues(null, "Contrato directo", "EST", "Outsourcing",
        ErrorMessage = "Modalidad no válida. Use: Contrato directo, EST u Outsourcing.")]
    public string? ModalidadContratacion { get; set; }

    /// <summary>
    /// Teléfono de contacto de la empresa: es el de su representante y lo ve la OMIL al gestionar un caso.
    /// Null (o ausente) lo deja igual; vacío lo borra.
    /// </summary>
    /// <example>+56 9 8765 4321</example>
    [RegularExpression(@"^\+?[0-9 ()\-]{8,20}$", ErrorMessage = "El teléfono no es válido (ej.: +56 9 8765 4321).")]
    [StringLength(20, ErrorMessage = "El teléfono admite hasta 20 caracteres.")]
    public string? Telefono { get; set; }
}

public record EmpresaPerfilDto(
    int Id,
    string RutEmpresa,
    string RazonSocial,
    int SectorIndustrialId,
    string Rubro,
    string? TipoEmpresa,
    string? Beneficios,
    string? DominioCorreo,
    string EstadoValidacion,
    string MiRol,
    string? ResenaEmpresa,
    string? ModalidadContratacion,
    bool TieneLogo,
    string? Telefono);

/// <summary>Nuevo rol de un miembro de la empresa (PATCH /api/empresas/me/usuarios/{id}/rol).</summary>
public class CambiarRolMiembroDto
{
    [Required(ErrorMessage = "El rol es obligatorio.")]
    [AllowedValues("Administrador", "Reclutador", ErrorMessage = "Rol no válido. Use: Administrador o Reclutador.")]
    public string Rol { get; set; } = string.Empty;
}

/// <summary>Datos de una persona que se suma a una empresa existente.</summary>
public abstract class MiembroNuevoDto
{
    [Required(ErrorMessage = "El RUN es obligatorio.")]
    [Run]
    public string Run { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 150 caracteres.")]
    public string NombreCompleto { get; set; } = string.Empty;

    /// <summary>Debe tener el mismo dominio que el correo de la empresa.</summary>
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [StringLength(100, ErrorMessage = "El correo admite hasta 100 caracteres.")]
    public string Email { get; set; } = string.Empty;

    [Phone(ErrorMessage = "El teléfono no es válido.")]
    [StringLength(20, ErrorMessage = "El teléfono admite hasta 20 caracteres.")]
    public string? Telefono { get; set; }
}

/// <summary>Reclutador de RR.HH. que el Administrador agrega a la cuenta de la empresa.</summary>
public class NuevoReclutadorDto : MiembroNuevoDto
{
    /// <summary>Contraseña inicial; el reclutador debería cambiarla (pendiente: cambio de contraseña).</summary>
    [Required(ErrorMessage = "La contraseña inicial es obligatoria.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "La contraseña debe tener entre 8 y 128 caracteres.")]
    public string Password { get; set; } = string.Empty;

    /// <summary>Aceptación explícita del reclutador que será enrolado.</summary>
    public bool AceptaTratamientoDatos { get; set; }
}

/// <summary>Alta presencial de un usuario en una empresa existente por la OMIL (T-07). La clave la genera el sistema.</summary>
public class AltaUsuarioEmpresaOmilDto : MiembroNuevoDto
{
    /// <example>Reclutador</example>
    [Required(ErrorMessage = "El rol es obligatorio.")]
    [AllowedValues("Administrador", "Reclutador", ErrorMessage = "Rol no válido. Use: Administrador o Reclutador.")]
    public string Rol { get; set; } = string.Empty;

    /// <summary>La persona firmó la autorización de tratamiento de datos.</summary>
    [Range(typeof(bool), "true", "true", ErrorMessage = "La persona debe autorizar el tratamiento de sus datos para crear la cuenta.")]
    public bool AceptaTratamientoDatos { get; set; }

    /// <summary>Dónde quedó archivado el documento firmado.</summary>
    /// <example>Folio 123, carpeta de atención presencial</example>
    [Required(ErrorMessage = "Indica dónde quedó el documento firmado.")]
    [StringLength(200, MinimumLength = 5, ErrorMessage = "El respaldo debe tener entre 5 y 200 caracteres.")]
    public string RespaldoConsentimiento { get; set; } = string.Empty;
}

public record MiembroEmpresaDto(int UsuarioId, string NombreCompleto, string Email, string Rol, bool Activo, DateTime FechaAltaUtc);

public record RubroDto(int Id, string Nombre, string? Descripcion);
