namespace ProviEmplea.Models;

public class CursoComplementario
{
    public int Id { get; set; }
    public int PerfilLaboralId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int AnioObtencion { get; set; }

    public PerfilLaboral PerfilLaboral { get; set; } = null!;
}
