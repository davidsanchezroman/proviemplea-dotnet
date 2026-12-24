namespace ProviEmplea.Models;

public class Comuna
{
    public int Id { get; set; }
    public int RegionId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool EsProvidencia { get; set; }

    public Region Region { get; set; } = null!;
}