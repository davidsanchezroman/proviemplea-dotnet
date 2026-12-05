using System.ComponentModel.DataAnnotations;

namespace ProviEmplea.DTOs;

/// <summary>Filtros combinables de la vitrina (query string). Todos son opcionales.</summary>
public class FiltrosVitrinaDto
{
    /// <summary>Texto contenido en la carrera u ocupación (sin distinguir tildes ni mayúsculas).</summary>
    /// <example>analista</example>
    [StringLength(100)]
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

/// <summary>Perfil anónimo tal como lo ve una empresa. Sin datos personales.</summary>
public record TalentoDto(
    string CodigoTalento,
    string? ResumenLaboral,
    string? PortafolioUrl,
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
