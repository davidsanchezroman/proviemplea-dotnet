namespace ProviEmplea.Models;

/// <summary>Usuario de una empresa (administrador o reclutador de RR.HH.). Uno por usuario.</summary>
public class UsuarioEmpresa
{
    public int UsuarioId { get; set; }
    public int EmpresaId { get; set; }
    public string Rol { get; set; } = RolesEmpresa.Reclutador;
    public DateTime FechaAlta { get; set; } = DateTime.UtcNow;

    public Usuario Usuario { get; set; } = null!;
    public Empresa Empresa { get; set; } = null!;
}

public static class RolesEmpresa
{
    /// <summary>Edita el perfil corporativo y gestiona subusuarios.</summary>
    public const string Administrador = "Administrador";

    /// <summary>Usa la plataforma (vitrina, solicitudes) sin administrar la cuenta.</summary>
    public const string Reclutador = "Reclutador";
}
