namespace ProviEmplea.Models;

public class Empresa
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string RutEmpresa { get; set; } = string.Empty;
    public string RazonSocial { get; set; } = string.Empty;
    public int SectorIndustrialId { get; set; }
    public string EstadoValidacion { get; set; } = "Pendiente";

    // Relaciones
    public Usuario Usuario { get; set; } = null!;
    public CategoriaEmpleo SectorIndustrial { get; set; } = null!;
    public ICollection<OfertaLaboral> OfertasLaborales { get; set; } = new List<OfertaLaboral>();
}