namespace ProviEmplea.DTOs;

/// <summary>Respuesta del registro. No devuelve datos personales más allá del correo ingresado.</summary>
public record RegistroVecinoRespuestaDto(
    int Id,
    string Email,
    string EstadoValidacion,
    string Mensaje);
