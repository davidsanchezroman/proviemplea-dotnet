namespace ProviEmplea.Models;

public class IdiomaPerfil
{
    public int Id { get; set; }
    public int PerfilLaboralId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string? Nivel { get; set; }

    public PerfilLaboral PerfilLaboral { get; set; } = null!;
}
