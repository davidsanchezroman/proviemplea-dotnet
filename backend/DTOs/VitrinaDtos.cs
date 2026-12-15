using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.DTOs;

/// <summary>Filtros combinables de la vitrina (query string). Todos son opcionales.</summary>
public class FiltrosVitrinaDto
{
    /// <summary>Texto contenido en la carrera u ocupación (sin distinguir tildes ni mayúsculas).</summary>
    /// <example>analista</example>
    [StringLength(100, ErrorMessage = "La carrera admite hasta 100 caracteres.")]
    public string? Carrera { get; set; }

    /// <example>Universitaria</example>
    [AllowedValues(null, "Básica", "Media", "Técnica", "Universitaria", "Postgrado",
        ErrorMessage = "Nivel educacional no válido. Use: Básica, Media, Técnica, Universitaria o Postgrado.")]
    public string? NivelEducacional { get; set; }

    /// <summary>Competencias requeridas; el perfil debe tenerlas todas. Ej.: ?competencias=SQL&amp;competencias=C%23</summary>
    [MaxLength(5, ErrorMessage = "Máximo 5 competencias por búsqueda.")]
    public List<string> Competencias { get; set; } = [];

    /// <summary>Idiomas requeridos; el perfil debe tenerlos todos.</summary>
    [MaxLength(5, ErrorMessage = "Máximo 5 idiomas por búsqueda.")]
    public List<string> Idiomas { get; set; } = [];

    [Range(0, 60, ErrorMessage = "Los años de experiencia deben estar entre 0 y 60.")]
    public int? AnosExperienciaMinimo { get; set; }

    /// <summary>
    /// Renta máxima en CLP. Como la vitrina solo expone rangos, incluye los rangos que
    /// comienzan en o bajo este monto.
    /// </summary>
    [Range(typeof(decimal), "0", "100000000", ErrorMessage = "La renta máxima debe estar entre 0 y 100.000.000.")]
    public decimal? RentaMaxima { get; set; }

    /// <summary>Con RentaMaxima: incluir perfiles que no informaron renta (por defecto sí).</summary>
    public bool IncluirRentaNoInformada { get; set; } = true;

    /// <summary>true: solo perfiles con marca de inclusión laboral (Ley 21.015).</summary>
    public bool SoloLey21015 { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "La página debe ser 1 o mayor.")]
    public int Pagina { get; set; } = 1;

    [Range(1, 50, ErrorMessage = "El tamaño de página debe estar entre 1 y 50.")]
    public int TamanoPagina { get; set; } = 20;
}

/// <summary>
/// Perfil resumido que ve cualquier empresa aprobada en la vitrina. Sin datos personales y
/// sin empleadores, descripciones ni cursos: el CV completo (<see cref="TalentoDto"/>) solo
/// se entrega cuando la OMIL autoriza una solicitud (PB_14, acuerdo con la OMIL del 26/11).
/// </summary>
public record TalentoResumenDto(
    string CodigoTalento,
    string? ResumenLaboral,
    string CarreraOcupacion,
    string NivelEducacional,
    int AnosExperiencia,
    IReadOnlyList<string> Competencias,
    IReadOnlyList<IdiomaPerfilDto> Idiomas,
    IReadOnlyList<AntecedenteEducacionalAnonimoDto> AntecedentesEducacionales,
    IReadOnlyList<ExperienciaResumidaDto> ExperienciasLaborales,
    bool? DiscapacidadLey21015,
    string RangoRenta);

/// <summary>Experiencia en la vitrina: cargo y años, sin el nombre del empleador ni la descripción.</summary>
public record ExperienciaResumidaDto(string Cargo, int AnioInicio, int? AnioTermino, bool ActualmenteTrabajando);

/// <summary>CV ciego completo: lo recibe la empresa solo con una solicitud en EnGestion o DerivadoEmpresa. Sin datos personales.</summary>
public record TalentoDto(
    string CodigoTalento,
    string? ResumenLaboral,
    string CarreraOcupacion,
    string NivelEducacional,
    int AnosExperiencia,
    IReadOnlyList<string> Competencias,
    IReadOnlyList<IdiomaPerfilDto> Idiomas,
    IReadOnlyList<AntecedenteEducacionalAnonimoDto> AntecedentesEducacionales,
    IReadOnlyList<ExperienciaLaboralAnonimaDto> ExperienciasLaborales,
    IReadOnlyList<CursoComplementarioAnonimoDto> CursosComplementarios,
    bool? DiscapacidadLey21015,
    string RangoRenta);

public record PaginaDto<T>(int Pagina, int TamanoPagina, int TotalResultados, int TotalPaginas, IReadOnlyList<T> Resultados);
