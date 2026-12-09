using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Validation;

namespace ProviEmplea.Services;

public sealed class DatosTitularService : IDatosTitularService
{
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _reloj;
    private readonly IPasswordHasher<Usuario> _hasher;

    public DatosTitularService(
        ApplicationDbContext db,
        TimeProvider reloj,
        IPasswordHasher<Usuario> hasher)
    {
        _db = db;
        _reloj = reloj;
        _hasher = hasher;
    }

    /// <summary>
    /// Cambia la contraseña de la cuenta autenticada tras verificar la actual. Sirve a los tres roles,
    /// incluido el reclutador que recibió una contraseña inicial de su administrador.
    /// ponytail: el token vigente no se revoca (no hay lista de revocación); expira a los 60 minutos.
    /// </summary>
    public async Task<Resultado<bool>> CambiarContrasenaAsync(int usuarioId, CambiarContrasenaDto dto, CancellationToken ct = default)
    {
        var usuario = await _db.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId, ct);
        if (usuario is null) return Resultado<bool>.NoEncontrado("No se encontró la cuenta.");
        if (!usuario.Activo) return Resultado<bool>.Prohibido("La cuenta está bloqueada para cambios.");
        if (AuthService.VerificarClave(_hasher, usuario, dto.ContrasenaActual) == PasswordVerificationResult.Failed)
            return Resultado<bool>.Invalido(nameof(dto.ContrasenaActual), "La contraseña actual no es correcta.");
        if (dto.ContrasenaNueva == dto.ContrasenaActual)
            return Resultado<bool>.Invalido(nameof(dto.ContrasenaNueva), "La contraseña nueva debe ser distinta de la actual.");

        usuario.PasswordHash = _hasher.HashPassword(usuario, dto.ContrasenaNueva);
        AgregarAuditoria(usuarioId, usuario.TipoUsuario, "Modificacion", "Credenciales", usuarioId.ToString(), "GestionCuenta");
        await _db.SaveChangesAsync(ct);
        return Resultado<bool>.Ok(true);
    }

    public async Task<Resultado<DatosTitularDto>> ObtenerAsync(int usuarioId, CancellationToken ct = default)
    {
        var usuario = await _db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u => u.Id == usuarioId, ct);
        if (usuario is null) return Resultado<DatosTitularDto>.NoEncontrado("No se encontró la cuenta.");

        AgregarAuditoria(usuarioId, usuario.TipoUsuario, "ConsultaPropia", "DatosPersonales", usuarioId.ToString(), "AccesoTitular");
        await _db.SaveChangesAsync(ct);
        return Resultado<DatosTitularDto>.Ok(ADatos(usuario));
    }

    public async Task<Resultado<DatosTitularDto>> ActualizarAsync(
        int usuarioId, ActualizarDatosTitularDto dto, CancellationToken ct = default)
    {
        var usuario = await _db.Usuarios.SingleOrDefaultAsync(u => u.Id == usuarioId, ct);
        if (usuario is null) return Resultado<DatosTitularDto>.NoEncontrado("No se encontró la cuenta.");
        if (!usuario.Activo) return Resultado<DatosTitularDto>.Prohibido("La cuenta está bloqueada para cambios.");

        var run = RunChileno.Normalizar(dto.Run);
        if (run is null) return Resultado<DatosTitularDto>.Invalido(nameof(dto.Run), "El RUN no es válido.");
        var email = dto.Email.Trim().ToLowerInvariant();
        if (!await _db.Comunas.AnyAsync(c => c.Id == dto.ComunaId, ct))
            return Resultado<DatosTitularDto>.Invalido(nameof(dto.ComunaId), "La comuna indicada no existe.");
        if (await _db.Usuarios.AnyAsync(u => u.Id != usuarioId && (u.Run == run || u.Email == email), ct))
            return Resultado<DatosTitularDto>.Conflicto("El RUN o correo ya está asociado a otra cuenta.");

        usuario.Run = run;
        usuario.NombreCompleto = dto.NombreCompleto.Trim();
        usuario.Email = email;
        usuario.Telefono = Limpiar(dto.Telefono);
        usuario.Direccion = Limpiar(dto.Direccion);
        usuario.ComunaId = dto.ComunaId;
        AgregarAuditoria(usuarioId, usuario.TipoUsuario, "Rectificacion", "DatosPersonales", usuarioId.ToString(), "DerechosTitular");
        await _db.SaveChangesAsync(ct);
        return Resultado<DatosTitularDto>.Ok(ADatos(usuario));
    }

    public async Task<Resultado<ExportacionTitularDto>> ExportarAsync(int usuarioId, CancellationToken ct = default)
    {
        var usuario = await _db.Usuarios.AsNoTracking()
            .Include(u => u.MembresiaEmpresa).ThenInclude(m => m!.Empresa).ThenInclude(e => e.SectorIndustrial)
            .SingleOrDefaultAsync(u => u.Id == usuarioId, ct);
        if (usuario is null) return Resultado<ExportacionTitularDto>.NoEncontrado("No se encontró la cuenta.");

        var perfil = await _db.PerfilesLaborales.AsNoTracking()
            .Include(p => p.IdiomasPerfil)
            .SingleOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);
        var estudios = perfil is null
            ? []
            : await _db.AntecedentesEducacionales.AsNoTracking().Where(a => a.PerfilLaboralId == perfil.Id)
                .OrderBy(a => a.FechaInicio).ThenBy(a => a.Id)
                .Select(a => new AntecedenteEducacionalRespuestaDto(
                    a.Id, a.Titulo, a.NivelEducacional, a.Institucion, a.FechaInicio, a.FechaTermino, a.EnCurso))
                .ToListAsync(ct);
        var experiencias = perfil is null
            ? []
            : await _db.ExperienciasLaborales.AsNoTracking().Where(a => a.PerfilLaboralId == perfil.Id)
                .OrderBy(a => a.FechaInicio).ThenBy(a => a.Id)
                .Select(a => new ExperienciaLaboralRespuestaDto(
                    a.Id, a.Cargo, a.Empresa, a.Descripcion, a.FechaInicio, a.FechaTermino, a.ActualmenteTrabajando))
                .ToListAsync(ct);
        var cursos = perfil is null
            ? []
            : await _db.CursosComplementarios.AsNoTracking().Where(c => c.PerfilLaboralId == perfil.Id)
                .OrderBy(c => c.AnioObtencion).ThenBy(c => c.Id)
                .Select(c => new CursoComplementarioRespuestaDto(c.Id, c.Nombre, c.AnioObtencion))
                .ToListAsync(ct);
        var consentimientos = await _db.Consentimientos.AsNoTracking()
            .Where(c => c.UsuarioId == usuarioId)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .ToListAsync(ct);
        var estados = consentimientos.GroupBy(c => c.Tipo, StringComparer.Ordinal)
            .Select(g => g.First())
            .Select(c => new EstadoConsentimientoDto(c.Tipo, c.Aceptado, c.VersionDocumento,
                new DateTimeOffset(DateTime.SpecifyKind(c.FechaUtc, DateTimeKind.Utc))))
            .ToArray();

        AgregarAuditoria(usuarioId, usuario.TipoUsuario, "Exportacion", "DatosTitular", usuarioId.ToString(), "PortabilidadTitular");
        await _db.SaveChangesAsync(ct);

        var empresa = usuario.MembresiaEmpresa?.Empresa is { } e
            ? new EmpresaTitularDto(e.RutEmpresa, e.RazonSocial, e.SectorIndustrial.Nombre,
                e.TipoEmpresa, e.Beneficios, usuario.MembresiaEmpresa.Rol, e.ResenaEmpresa, e.ModalidadContratacion)
            : null;
        return Resultado<ExportacionTitularDto>.Ok(new ExportacionTitularDto(
            ADatos(usuario), empresa, perfil is null ? null : APerfil(perfil), estudios, experiencias, cursos, estados));
    }

    private void AgregarAuditoria(int actorId, string rol, string accion, string recurso, string recursoId, string finalidad) =>
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = actorId,
            ActorRol = rol,
            Accion = accion,
            Recurso = recurso,
            RecursoId = recursoId,
            Finalidad = finalidad,
            FechaUtc = _reloj.GetUtcNow().UtcDateTime,
        });

    private static DatosTitularDto ADatos(Usuario u) => new(
        u.Id, u.TipoUsuario, u.Run, u.NombreCompleto, u.Email, u.Telefono, u.Direccion, u.ComunaId,
        new DateTimeOffset(DateTime.SpecifyKind(u.FechaRegistro, DateTimeKind.Utc)));

    private static PerfilProfesionalRespuestaDto APerfil(PerfilLaboral p) => new(
        CodigoTalento.Formatear(p.Id), p.CarreraOcupacion, p.ResumenLaboral,
        p.NivelEducacional, p.AnosExperiencia,
        p.PretensionRenta, Separar(p.CompetenciasTecnicas),
        p.IdiomasPerfil.OrderBy(i => i.Id)
            .Select(i => new IdiomaPerfilDto { Nombre = i.Nombre, Nivel = i.Nivel })
            .ToList(), p.DiscapacidadLey21015,
        DateTime.SpecifyKind(p.FechaActualizacion, DateTimeKind.Utc),
        p.FechaContratacionUtc is null, p.FechaContratacionUtc);

    private static IReadOnlyList<string> Separar(string? valor) =>
        string.IsNullOrWhiteSpace(valor)
            ? []
            : valor.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static string? Limpiar(string? valor) => string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}
