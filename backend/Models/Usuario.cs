namespace ProviEmplea.Models;

public class Usuario
{
    public int Id { get; set; }
    public string Run { get; set; } = string.Empty;
    public string NombreCompleto { get; set; } = string.Empty;
    /// <summary>Nulo solo en altas presenciales de personas sin correo (T-07): no pueden ingresar.</summary>
    public string? Email { get; set; }
    public string? Telefono { get; set; }
    public string? Direccion { get; set; }
    public int? ComunaId { get; set; }
    public string TipoUsuario { get; set; } = "Vecino";
    public DateTime FechaRegistro { get; set; } = DateTime.UtcNow;
    public DateTime? FechaUltimaActividadUtc { get; set; }
    public bool Activo { get; set; } = true;
    public string? PasswordHash { get; set; }
    /// <summary>La clave es temporal: no se puede usar la cuenta hasta cambiarla (T-07).</summary>
    public bool DebeCambiarClave { get; set; }
    /// <summary>Ejecutivo OMIL que creó la cuenta en atención presencial; nulo si se registró por su cuenta.</summary>
    public int? CreadoPorAdminId { get; set; }
    public string EstadoValidacion { get; set; } = EstadosValidacion.Pendiente;

    // Relaciones
    public Comuna? Comuna { get; set; }
    public PerfilLaboral? PerfilLaboral { get; set; }
    public Empresa? Empresa { get; set; }
    public UsuarioEmpresa? MembresiaEmpresa { get; set; }
    public ICollection<ComprobanteResidencia> ComprobantesResidencia { get; set; } = new List<ComprobanteResidencia>();
    public ICollection<Consentimiento> Consentimientos { get; set; } = new List<Consentimiento>();
}

public static class EstadosValidacion
{
    public const string Pendiente = "Pendiente";
    public const string Aprobada = "Aprobada";
    public const string Rechazada = "Rechazada";
}
