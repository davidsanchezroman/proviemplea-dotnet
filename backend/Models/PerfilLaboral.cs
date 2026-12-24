namespace ProviEmplea.Models;

public class PerfilLaboral
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string CarreraOcupacion { get; set; } = string.Empty;
    public string NivelEducacional { get; set; } = string.Empty;
    public string? ResumenLaboral { get; set; }
    public string? PortafolioUrl { get; set; }
    public int AnosExperiencia { get; set; }
    public decimal? PretensionRenta { get; set; }
    public string? CompetenciasTecnicas { get; set; }
    // Texto de apoyo a filtros; los idiomas normalizados viven en IdiomasPerfil.
    public string? Idiomas { get; set; }
    public bool? DiscapacidadLey21015 { get; set; }
    public DateTime FechaActualizacion { get; set; } = DateTime.UtcNow;

    /// <summary>Fecha en que la OMIL registró la contratación; null = disponible en la vitrina (V16).</summary>
    public DateTimeOffset? FechaContratacionUtc { get; set; }

    // Relaciones
    public Usuario Usuario { get; set; } = null!;
    public ICollection<Postulacion> Postulaciones { get; set; } = new List<Postulacion>();
    public ICollection<SolicitudTalento> SolicitudesTalento { get; set; } = new List<SolicitudTalento>();
    public ICollection<AntecedenteEducacional> AntecedentesEducacionales { get; set; } = new List<AntecedenteEducacional>();
    public ICollection<ExperienciaLaboral> ExperienciasLaborales { get; set; } = new List<ExperienciaLaboral>();
    public ICollection<IdiomaPerfil> IdiomasPerfil { get; set; } = new List<IdiomaPerfil>();
    public ICollection<CursoComplementario> CursosComplementarios { get; set; } = new List<CursoComplementario>();
}