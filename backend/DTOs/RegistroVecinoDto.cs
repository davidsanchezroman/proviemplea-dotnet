using System.ComponentModel.DataAnnotations;
using ProviEmplea.Validation;

namespace ProviEmplea.DTOs;

/// <summary>Datos del formulario de registro de vecino (multipart/form-data).</summary>
public class RegistroVecinoDto
{
    /// <example>12.345.678-5</example>
    [Required(ErrorMessage = "El RUN es obligatorio.")]
    [Run]
    public string Run { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 150 caracteres.")]
    public string NombreCompleto { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [StringLength(100, ErrorMessage = "El correo admite hasta 100 caracteres.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "La contraseña debe tener entre 8 y 128 caracteres.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Phone(ErrorMessage = "El teléfono no es válido.")]
    [StringLength(20, ErrorMessage = "El teléfono admite hasta 20 caracteres.")]
    public string? Telefono { get; set; }

    [StringLength(250, ErrorMessage = "La dirección admite hasta 250 caracteres.")]
    public string? Direccion { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Debe indicar una comuna.")]
    public int ComunaId { get; set; }

    /// <summary>Aceptación explícita de la finalidad de tratamiento mostrada por la API.</summary>
    [Range(typeof(bool), "true", "true", ErrorMessage = "Debes aceptar la política de privacidad para registrarte.")]
    public bool AceptaTratamientoDatos { get; set; }

    /// <summary>Comprobante de residencia: PDF, PNG o JPG de hasta 5 MB.</summary>
    [Required(ErrorMessage = "Debe adjuntar el comprobante de residencia.")]
    public IFormFile Comprobante { get; set; } = null!;
}

/// <summary>Comprobante nuevo de un vecino rechazado, que se identifica con su correo y contraseña.</summary>
public class NuevoComprobanteDto
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    /// <summary>Comprobante de residencia: PDF, PNG o JPG de hasta 5 MB.</summary>
    [Required(ErrorMessage = "Debe adjuntar el comprobante de residencia.")]
    public IFormFile Comprobante { get; set; } = null!;
}
