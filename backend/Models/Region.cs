namespace ProviEmplea.Models;

public class Region
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public ICollection<Comuna> Comunas { get; set; } = new List<Comuna>();
}