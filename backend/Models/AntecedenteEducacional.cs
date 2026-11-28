namespace ProviEmplea.Models;

public class AntecedenteEducacional
{
    public int Id { get; set; }
    public int PerfilLaboralId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string NivelEducacional { get; set; } = string.Empty;
    public string Institucion { get; set; } = string.Empty;
    public DateOnly FechaInicio { get; set; }
    public DateOnly? FechaTermino { get; set; }
    public bool EnCurso { get; set; }

    public PerfilLaboral PerfilLaboral { get; set; } = null!;
}
