using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Validation;

namespace ProviEmplea.Services;

public class PerfilService : IPerfilService
{
    // Las listas se guardan como texto separado por comas (columnas existentes de la vista).
    private const string Separador = ", ";

    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _reloj;
    private readonly IAuditoriaDatosService _auditoria;

    public PerfilService(ApplicationDbContext db, TimeProvider reloj, IAuditoriaDatosService auditoria)
    {
        _db = db;
        _reloj = reloj;
        _auditoria = auditoria;
    }

    public async Task<PerfilProfesionalRespuestaDto?> ObtenerAsync(int usuarioId, CancellationToken ct = default)
    {
        var perfil = await _db.PerfilesLaborales.AsNoTracking().SingleOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
        if (perfil is not null)
            await _auditoria.RegistrarAsync(usuarioId, Roles.Vecino, "ConsultaPropia", "Perfil", perfil.Id.ToString(), "GestionCV", ct);
        return perfil is null ? null : ARespuesta(perfil);
    }

    public async Task<ResultadoPerfil> GuardarAsync(int usuarioId, PerfilProfesionalDto dto, CancellationToken ct = default)
    {
        // El token puede seguir vigente después de desactivar la cuenta: se revisa en la BD.
        var usuario = await _db.Usuarios.AsNoTracking()
            .Where(u => u.Id == usuarioId && u.Activo && u.TipoUsuario == Roles.Vecino)
            .Select(u => new { u.NombreCompleto })
            .SingleOrDefaultAsync(ct);
        if (usuario is null) return ResultadoPerfil.NoHabilitado();

        var errores = new Dictionary<string, string[]>();
        var competencias = LimpiarLista(dto.Competencias, nameof(dto.Competencias), usuario.NombreCompleto, errores);
        var idiomas = LimpiarLista(dto.Idiomas, nameof(dto.Idiomas), usuario.NombreCompleto, errores);
        var motivoCarrera = DetectorPii.Detectar(dto.CarreraOcupacion, usuario.NombreCompleto);
        if (motivoCarrera is not null)
            errores[nameof(dto.CarreraOcupacion)] = [$"La carrera u ocupación {motivoCarrera}. El CV ciego no puede incluir datos personales."];
        if (errores.Count > 0) return ResultadoPerfil.Invalido(errores);

        var perfil = await _db.PerfilesLaborales.SingleOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
        var creado = perfil is null;
        if (perfil is null)
        {
            perfil = new PerfilLaboral { UsuarioId = usuarioId };
            _db.PerfilesLaborales.Add(perfil);
        }

        perfil.CarreraOcupacion = dto.CarreraOcupacion.Trim();
        perfil.NivelEducacional = dto.NivelEducacional;
        perfil.AnosExperiencia = dto.AnosExperiencia;
        perfil.PretensionRenta = dto.PretensionRenta;
        perfil.CompetenciasTecnicas = competencias.Count > 0 ? string.Join(Separador, competencias) : null;
        perfil.Idiomas = idiomas.Count > 0 ? string.Join(Separador, idiomas) : null;
        var consentimientoInclusion = await ConsentimientoVigenteAsync(usuarioId, TiposConsentimiento.InclusionLaboral, ct);
        if (dto.DiscapacidadLey21015 && !consentimientoInclusion)
            return ResultadoPerfil.Invalido(new Dictionary<string, string[]>
            {
                [nameof(dto.DiscapacidadLey21015)] = ["Para registrar este dato debes aceptar por separado su tratamiento."]
            });

        perfil.DiscapacidadLey21015 = consentimientoInclusion ? dto.DiscapacidadLey21015 : null;
        perfil.FechaActualizacion = _reloj.GetUtcNow().UtcDateTime;

        await _db.SaveChangesAsync(ct);
        await _auditoria.RegistrarAsync(usuarioId, Roles.Vecino, "Modificacion", "Perfil", perfil.Id.ToString(), "GestionCV", ct);
        return ResultadoPerfil.Ok(ARespuesta(perfil), creado);
    }

    /// <summary>Recorta, quita duplicados (sin distinguir mayúsculas) y valida cada ítem.</summary>
    private static List<string> LimpiarLista(List<string>? items, string campo, string nombreCompleto, Dictionary<string, string[]> errores)
    {
        var limpios = new List<string>();
        var mensajes = new List<string>();

        foreach (var item in (items ?? []).Select(i => i?.Trim() ?? string.Empty))
        {
            if (item.Length is < PerfilProfesionalDto.LargoMinimoItem or > PerfilProfesionalDto.LargoMaximoItem)
                mensajes.Add($"\"{Recortar(item)}\": cada ítem debe tener entre {PerfilProfesionalDto.LargoMinimoItem} y {PerfilProfesionalDto.LargoMaximoItem} caracteres.");
            else if (DetectorPii.Detectar(item, nombreCompleto) is { } motivo)
                mensajes.Add($"Un ítem {motivo}. El CV ciego no puede incluir datos personales.");
            else if (item.Contains(','))
                mensajes.Add($"\"{Recortar(item)}\": separa los ítems en elementos distintos, sin comas.");
            else if (!limpios.Contains(item, StringComparer.OrdinalIgnoreCase))
                limpios.Add(item);
        }

        if (mensajes.Count > 0) errores[campo] = [.. mensajes];
        return limpios;
    }

    // No repetir en el mensaje de error un texto que podría contener PII.
    private static string Recortar(string texto) => texto.Length <= 20 ? texto : texto[..20] + "…";

    private static IReadOnlyList<string> Separar(string? texto) =>
        string.IsNullOrWhiteSpace(texto)
            ? []
            : texto.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    public async Task<Resultado<DisponibilidadPerfilDto>> CambiarDisponibilidadAsync(
        int usuarioId, bool disponible, CancellationToken ct = default)
    {
        if (!disponible)
            return Resultado<DisponibilidadPerfilDto>.Invalido(
                nameof(CambiarDisponibilidadDto.Disponible),
                "Solo puedes volver a publicar tu perfil; la contratación la registra la OMIL.");

        var perfil = await _db.PerfilesLaborales
            .SingleOrDefaultAsync(p => p.UsuarioId == usuarioId && p.Usuario.Activo, ct);
        if (perfil is null)
            return Resultado<DisponibilidadPerfilDto>.NoEncontrado("Aún no has creado tu perfil profesional.");

        if (perfil.FechaContratacionUtc is not null)
        {
            // La contratación la registró la OMIL; queda constancia de que el vecino la dejó sin efecto.
            perfil.FechaContratacionUtc = null;
            perfil.FechaActualizacion = _reloj.GetUtcNow().UtcDateTime;
            await _auditoria.RegistrarAsync(usuarioId, Roles.Vecino, "Modificacion", "Perfil",
                perfil.Id.ToString(), "GestionCV", ct);
            await _db.SaveChangesAsync(ct);
        }
        return Resultado<DisponibilidadPerfilDto>.Ok(
            new DisponibilidadPerfilDto(perfil.FechaContratacionUtc is null, perfil.FechaContratacionUtc));
    }

    private static PerfilProfesionalRespuestaDto ARespuesta(PerfilLaboral p) => new(
        CodigoTalento.Formatear(p.Id),
        p.CarreraOcupacion,
        p.NivelEducacional,
        p.AnosExperiencia,
        p.PretensionRenta,
        Separar(p.CompetenciasTecnicas),
        Separar(p.Idiomas),
        p.DiscapacidadLey21015,
        DateTime.SpecifyKind(p.FechaActualizacion, DateTimeKind.Utc),
        p.FechaContratacionUtc is null,
        p.FechaContratacionUtc);

    private Task<bool> ConsentimientoVigenteAsync(int usuarioId, string tipo, CancellationToken ct) =>
        _db.Consentimientos
            .Where(c => c.UsuarioId == usuarioId && c.Tipo == tipo)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .Select(c => c.Aceptado)
            .FirstOrDefaultAsync(ct);
}
