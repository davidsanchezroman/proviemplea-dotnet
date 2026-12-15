using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.DTOs;

public class LoginDto
{
    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;
}

/// <summary>Token para el header "Authorization: Bearer {token}".</summary>
public record LoginRespuestaDto(
    string Token,
    DateTime ExpiraEnUtc,
    int UsuarioId,
    string TipoUsuario,
    string EstadoValidacion,
    bool DebeCambiarClave);

/// <summary>
/// Identidad para la barra superior (GET /api/auth/sesion). El front la guarda solo en memoria:
/// la sesión de localStorage sigue sin PII.
/// </summary>
public record SesionDto(string NombreCompleto, string TipoUsuario, string? RazonSocial, string? RolEmpresa);

/// <summary>Cambio de contraseña de la cuenta autenticada (PUT /api/usuarios/me/contrasena).</summary>
public class CambiarContrasenaDto
{
    [Required(ErrorMessage = "La contraseña actual es obligatoria.")]
    [StringLength(128, ErrorMessage = "La contraseña actual no es correcta.")]
    [DataType(DataType.Password)]
    public string ContrasenaActual { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña nueva es obligatoria.")]
    [StringLength(128, MinimumLength = 8, ErrorMessage = "La contraseña debe tener entre 8 y 128 caracteres.")]
    [DataType(DataType.Password)]
    public string ContrasenaNueva { get; set; } = string.Empty;
}
