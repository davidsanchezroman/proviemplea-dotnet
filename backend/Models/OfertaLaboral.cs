namespace ProviEmplea.Models;

public class OfertaLaboral
{
    public int Id { get; set; }
    public int EmpresaId { get; set; }
    public int CategoriaId { get; set; }
    public int ComunaId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public decimal? RentaOfrecida { get; set; }
    public bool Activa { get; set; } = true;
    public DateTime FechaPublicacion { get; set; } = DateTime.Now;

    // Relaciones
    public Empresa Empresa { get; set; } = null!;
    public CategoriaEmpleo Categoria { get; set; } = null!;
    public Comuna Comuna { get; set; } = null!;
    public ICollection<Postulacion> Postulaciones { get; set; } = new List<Postulacion>();
}