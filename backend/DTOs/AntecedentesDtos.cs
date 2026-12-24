using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.DTOs;

public class AntecedenteEducacionalDto : IValidatableObject
{
    [Required(ErrorMessage = "El título es obligatorio.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "El título debe tener entre 2 y 120 caracteres.")]
    public string Titulo { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nivel educacional es obligatorio.")]
    [AllowedValues("Básica", "Media", "Técnica", "Universitaria", "Postgrado", ErrorMessage = "Nivel educacional no válido. Use: Básica, Media, Técnica, Universitaria o Postgrado.")]
    public string NivelEducacional { get; set; } = string.Empty;

    [Required(ErrorMessage = "La institución es obligatoria.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "La institución debe tener entre 2 y 120 caracteres.")]
    public string Institucion { get; set; } = string.Empty;

    public DateOnly FechaInicio { get; set; }
    public DateOnly? FechaTermino { get; set; }
    public bool EnCurso { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FechaInicio == default)
            yield return new ValidationResult("La fecha de inicio es obligatoria.", [nameof(FechaInicio)]);

        if (FechaTermino is { } termino && termino < FechaInicio)
            yield return new ValidationResult("La fecha de término debe ser igual o posterior al inicio.", [nameof(FechaTermino)]);

        if (EnCurso && FechaTermino is not null)
            yield return new ValidationResult("Un estudio en curso no puede tener fecha de término.", [nameof(FechaTermino)]);
    }
}

public record AntecedenteEducacionalRespuestaDto(
    int Id,
    string Titulo,
    string NivelEducacional,
    string Institucion,
    DateOnly FechaInicio,
    DateOnly? FechaTermino,
    bool EnCurso);

public record AntecedenteEducacionalAnonimoDto(
    string NivelEducacional,
    int? AnioEgreso,
    string? Carrera,
    bool EnCurso);

public class ExperienciaLaboralDto : IValidatableObject
{
    [Required(ErrorMessage = "El cargo es obligatorio.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "El cargo debe tener entre 2 y 120 caracteres.")]
    public string Cargo { get; set; } = string.Empty;

    [Required(ErrorMessage = "El nombre de la empresa es obligatorio.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "El nombre de la empresa debe tener entre 2 y 120 caracteres.")]
    public string Empresa { get; set; } = string.Empty;

    [StringLength(1200, ErrorMessage = "La descripción admite hasta 1.200 caracteres.")]
    public string? Descripcion { get; set; }

    public DateOnly FechaInicio { get; set; }
    public DateOnly? FechaTermino { get; set; }
    public bool ActualmenteTrabajando { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (FechaInicio == default)
            yield return new ValidationResult("La fecha de inicio es obligatoria.", [nameof(FechaInicio)]);

        if (FechaTermino is { } termino && termino < FechaInicio)
            yield return new ValidationResult("La fecha de término debe ser igual o posterior al inicio.", [nameof(FechaTermino)]);

        if (ActualmenteTrabajando && FechaTermino is not null)
            yield return new ValidationResult("Un trabajo actual no puede tener fecha de término.", [nameof(FechaTermino)]);
    }
}

public record ExperienciaLaboralRespuestaDto(
    int Id,
    string Cargo,
    string Empresa,
    string? Descripcion,
    DateOnly FechaInicio,
    DateOnly? FechaTermino,
    bool ActualmenteTrabajando);

public record ExperienciaLaboralAnonimaDto(
    string Empresa,
    string Cargo,
    int AnioInicio,
    int? AnioTermino,
    string? Descripcion,
    bool ActualmenteTrabajando);

/// <summary>Curso complementario que el vecino incorpora al CV ciego.</summary>
public sealed class CursoComplementarioDto
{
    [Required(ErrorMessage = "El nombre del curso es obligatorio."), StringLength(150, MinimumLength = 2, ErrorMessage = "El nombre del curso debe tener entre 2 y 150 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Range(1900, 2100, ErrorMessage = "El año de obtención debe estar entre 1900 y 2100.")]
    public int AnioObtencion { get; set; }
}

/// <summary>Curso complementario publicado en el CV ciego.</summary>
public record CursoComplementarioRespuestaDto(int Id, string Nombre, int AnioObtencion);

/// <summary>Curso complementario publicado a las empresas desde el CV ciego.</summary>
public record CursoComplementarioAnonimoDto(string Nombre, int AnioObtencion);
