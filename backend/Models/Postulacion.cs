namespace ProviEmplea.Models;

public class Postulacion
{
    public int Id { get; set; }
    public int OfertaLaboralId { get; set; }
    public int PerfilLaboralId { get; set; }
    public DateTime FechaPostulacion { get; set; } = DateTime.Now;

    // Campos de IA y Fallback
    public decimal PorcentajeCompatibilidad { get; set; }
    public string MetodoEvaluacion { get; set; } = "GeminiAI";
    public string? DetalleAnalisisJson { get; set; }

    public string Estado { get; set; } = "Postulado";
    public string? ComentariosOMIL { get; set; }

    // Relaciones
    public OfertaLaboral OfertaLaboral { get; set; } = null!;
    public PerfilLaboral PerfilLaboral { get; set; } = null!;
}