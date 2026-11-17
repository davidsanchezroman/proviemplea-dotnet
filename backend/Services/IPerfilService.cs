using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IPerfilService
{
    /// <summary>Perfil del vecino o null si aún no lo crea.</summary>
    Task<PerfilProfesionalRespuestaDto?> ObtenerAsync(int usuarioId, CancellationToken ct = default);

    /// <summary>Crea o reemplaza el perfil del vecino.</summary>
    Task<ResultadoPerfil> GuardarAsync(int usuarioId, PerfilProfesionalDto dto, CancellationToken ct = default);
}

public record ResultadoPerfil(
    PerfilProfesionalRespuestaDto? Perfil,
    bool Creado,
    IReadOnlyDictionary<string, string[]>? ErroresValidacion,
    bool UsuarioNoHabilitado)
{
    public static ResultadoPerfil Ok(PerfilProfesionalRespuestaDto perfil, bool creado) => new(perfil, creado, null, false);
    public static ResultadoPerfil Invalido(IReadOnlyDictionary<string, string[]> errores) => new(null, false, errores, false);
    public static ResultadoPerfil NoHabilitado() => new(null, false, null, true);
}
