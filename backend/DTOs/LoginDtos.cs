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
    string EstadoValidacion);
