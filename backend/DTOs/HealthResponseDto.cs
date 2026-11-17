namespace ProviEmplea.DTOs;

/// <summary>Estado de la API y de su conexión a la base de datos.</summary>
public record HealthResponseDto(
    string Status,
    string Message,
    bool BaseDeDatosDisponible,
    DateTime Timestamp);
