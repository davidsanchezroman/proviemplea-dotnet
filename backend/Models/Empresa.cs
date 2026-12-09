namespace ProviEmplea.Models;

public class Empresa
{
    public int Id { get; set; }

    /// <summary>Usuario que registró la empresa (su primer Administrador).</summary>
    public int UsuarioId { get; set; }
    public string RutEmpresa { get; set; } = string.Empty;
    public string RazonSocial { get; set; } = string.Empty;
    public int SectorIndustrialId { get; set; }
    public string EstadoValidacion { get; set; } = EstadosValidacion.Pendiente;
    public string? TipoEmpresa { get; set; }
    public string? Beneficios { get; set; }
    public string? ResenaEmpresa { get; set; }
    public string? ModalidadContratacion { get; set; }

    /// <summary>Nombre del logo en el almacenamiento (lo genera el servidor); null si no tiene.</summary>
    public string? LogoArchivo { get; set; }

    /// <summary>Dominio del correo corporativo (p. ej. "andes.cl"); los subusuarios deben compartirlo.</summary>
    public string? DominioCorreo { get; set; }
    public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;

    // Relaciones
    public Usuario Usuario { get; set; } = null!;
    public CategoriaEmpleo SectorIndustrial { get; set; } = null!;
    public ICollection<OfertaLaboral> OfertasLaborales { get; set; } = new List<OfertaLaboral>();
    public ICollection<UsuarioEmpresa> Miembros { get; set; } = new List<UsuarioEmpresa>();
    public ICollection<SolicitudTalento> SolicitudesTalento { get; set; } = new List<SolicitudTalento>();
}

public static class TiposEmpresa
{
    public static readonly string[] Todos = ["Micro", "Pequeña", "Mediana", "Grande", "Sin fines de lucro", "Pública"];
}
