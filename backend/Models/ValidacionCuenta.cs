namespace ProviEmplea.Models;

/// <summary>Registro de auditoría de una aprobación o rechazo de cuenta por la OMIL.</summary>
public class ValidacionCuenta
{
    public int Id { get; set; }

    /// <summary>"Vecino" (CuentaId = Usuarios.Id) o "Empresa" (CuentaId = Empresas.Id).</summary>
    public string TipoCuenta { get; set; } = string.Empty;
    public int CuentaId { get; set; }
    public string EstadoNuevo { get; set; } = string.Empty;
    public string? Motivo { get; set; }
    public int AdminId { get; set; }
    public DateTime Fecha { get; set; } = DateTime.UtcNow;

    public Usuario Admin { get; set; } = null!;
}

public static class TiposCuenta
{
    public const string Vecino = "Vecino";
    public const string Empresa = "Empresa";
}
