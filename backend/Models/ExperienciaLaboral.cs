namespace ProviEmplea.Models;

public class ExperienciaLaboral
{
    public int Id { get; set; }
    public int PerfilLaboralId { get; set; }
    public string Cargo { get; set; } = string.Empty;
    public string Empresa { get; set; } = string.Empty;
    public string? Descripcion { get; set; }
    public DateOnly FechaInicio { get; set; }
    public DateOnly? FechaTermino { get; set; }
    public bool ActualmenteTrabajando { get; set; }

    public PerfilLaboral PerfilLaboral { get; set; } = null!;
}
