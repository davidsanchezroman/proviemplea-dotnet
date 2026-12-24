using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

/// <summary>
/// CV ciego del vecino. <c>adminId</c> es el ejecutivo OMIL que actúa en una atención presencial (T-06):
/// la auditoría lo registra como autor en lugar del vecino.
/// </summary>
public interface IPerfilService
{
    /// <summary>Perfil del vecino o null si aún no lo crea.</summary>
    Task<PerfilProfesionalRespuestaDto?> ObtenerAsync(int usuarioId, CancellationToken ct = default, int? adminId = null);

    /// <summary>Crea o reemplaza el perfil del vecino.</summary>
    Task<ResultadoPerfil> GuardarAsync(int usuarioId, PerfilProfesionalDto dto, CancellationToken ct = default, int? adminId = null);

    /// <summary>
    /// Vuelve a publicar en la vitrina el perfil de un vecino contratado (idempotente).
    /// Marcarse como no disponible no se permite: la contratación la registra la OMIL.
    /// "Disponible" solo indica que no hay contratación vigente: la vitrina además exige cuenta
    /// aprobada y consentimiento de datos personales vigente.
    /// </summary>
    Task<Resultado<DisponibilidadPerfilDto>> CambiarDisponibilidadAsync(
        int usuarioId, bool disponible, CancellationToken ct = default, int? adminId = null);

    /// <summary>
    /// Indica si la OMIL puede ver y editar el perfil en una atención presencial: el vecino existe, su
    /// cuenta está activa y mantiene vigente el consentimiento de datos personales.
    /// </summary>
    Task<Resultado<bool>> VerificarAccesoOmilAsync(int vecinoId, CancellationToken ct = default);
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
