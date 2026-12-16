using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.DTOs;

/// <summary>Datos del CV ciego que el vecino crea o actualiza. No incluye datos personales.</summary>
public class PerfilProfesionalDto
{
    public static readonly string[] NivelesEducacionales = ["Básica", "Media", "Técnica", "Universitaria", "Postgrado"];

    public const int MaxCompetencias = 30;
    public const int MaxIdiomas = 10;
    public const int LargoMinimoItem = 2;
    public const int LargoMaximoItem = 50;

    /// <example>Analista programador</example>
    [Required(ErrorMessage = "La carrera u ocupación es obligatoria.")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "La carrera u ocupación debe tener entre 2 y 100 caracteres.")]
    public string CarreraOcupacion { get; set; } = string.Empty;

    /// <summary>Resumen laboral breve que se publica en el CV ciego.</summary>
    [StringLength(1200, ErrorMessage = "El resumen laboral admite hasta 1.200 caracteres.")]
    public string? ResumenLaboral { get; set; }

    /// <example>Universitaria</example>
    [Required(ErrorMessage = "El nivel educacional es obligatorio.")]
    [AllowedValues("Básica", "Media", "Técnica", "Universitaria", "Postgrado",
        ErrorMessage = "Nivel educacional no válido. Use: Básica, Media, Técnica, Universitaria o Postgrado.")]
    public string NivelEducacional { get; set; } = string.Empty;

    [Range(0, 60, ErrorMessage = "Los años de experiencia deben estar entre 0 y 60.")]
    public int AnosExperiencia { get; set; }

    /// <summary>Pretensión de renta líquida mensual en CLP. En la vitrina solo se muestra el rango.</summary>
    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "La pretensión de renta debe estar entre 0 y 100.000.000.")]
    public decimal? PretensionRenta { get; set; }

    /// <example>["C#", "SQL Server", "Atención de público"]</example>
    [MaxLength(MaxCompetencias, ErrorMessage = "Máximo 30 competencias.")]
    public List<string> Competencias { get; set; } = [];

    /// <example>[{"nombre":"Inglés","nivel":"Intermedio"}]</example>
    [MaxLength(MaxIdiomas, ErrorMessage = "Máximo 10 idiomas.")]
    public List<IdiomaPerfilDto> Idiomas { get; set; } = [];

    /// <summary>Marca de inclusión laboral (Ley 21.015); la vitrina permite filtrar por ella.</summary>
    public bool DiscapacidadLey21015 { get; set; }
}

/// <summary>Idioma y nivel declarado por el vecino para el CV ciego.</summary>
public sealed class IdiomaPerfilDto
{
    [Required(ErrorMessage = "El idioma es obligatorio."), StringLength(50, MinimumLength = 2, ErrorMessage = "El idioma debe tener entre 2 y 50 caracteres.")]
    public string Nombre { get; init; } = string.Empty;

    [Required(ErrorMessage = "El nivel del idioma es obligatorio."), StringLength(40, MinimumLength = 2, ErrorMessage = "El nivel del idioma debe tener entre 2 y 40 caracteres.")]
    public string? Nivel { get; init; }
}

public record PerfilProfesionalRespuestaDto(
    string CodigoTalento,
    string CarreraOcupacion,
    string? ResumenLaboral,
    string NivelEducacional,
    int AnosExperiencia,
    decimal? PretensionRenta,
    IReadOnlyList<string> Competencias,
    IReadOnlyList<IdiomaPerfilDto> Idiomas,
    bool? DiscapacidadLey21015,
    DateTime FechaActualizacionUtc,
    bool Disponible,
    DateTimeOffset? FechaContratacionUtc);

/// <summary>El vecino vuelve a publicarse en la vitrina tras un proceso que terminó en contratación.</summary>
public sealed record CambiarDisponibilidadDto
{
    /// <summary>Solo se acepta true: las contrataciones las registra la OMIL.</summary>
    [Required(ErrorMessage = "Falta indicar la disponibilidad.")]
    public required bool? Disponible { get; init; }
}

/// <summary>Disponibilidad del perfil en la vitrina (RF_08).</summary>
public sealed record DisponibilidadPerfilDto(bool Disponible, DateTimeOffset? FechaContratacionUtc);
