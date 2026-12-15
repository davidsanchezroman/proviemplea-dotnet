using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Validation;

namespace ProviEmplea.Services;

public sealed class AntecedentesService : IAntecedentesService
{
    private const string MensajeSinPerfil = "Primero debes crear el perfil profesional.";
    private const string MensajeNoHabilitada = "La cuenta no está habilitada.";
    private readonly ApplicationDbContext _db;
    private readonly IAuditoriaDatosService _auditoria;

    public AntecedentesService(ApplicationDbContext db, IAuditoriaDatosService auditoria)
    {
        _db = db;
        _auditoria = auditoria;
    }

    public async Task<Resultado<IReadOnlyList<AntecedenteEducacionalRespuestaDto>>> ListarEstudiosAsync(
        int usuarioId, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<IReadOnlyList<AntecedenteEducacionalRespuestaDto>>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<IReadOnlyList<AntecedenteEducacionalRespuestaDto>>.NoEncontrado(MensajeSinPerfil);

        var estudios = await _db.AntecedentesEducacionales.AsNoTracking()
            .Where(a => a.PerfilLaboralId == perfilId)
            .OrderByDescending(a => a.FechaInicio).ThenByDescending(a => a.Id)
            .Select(a => ARespuesta(a))
            .ToListAsync(ct);
        await _auditoria.RegistrarCvAsync(usuarioId, adminId, "ConsultaPropia", "EstudiosPerfil", perfilId.ToString(), ct);
        return Resultado<IReadOnlyList<AntecedenteEducacionalRespuestaDto>>.Ok(estudios);
    }

    public async Task<Resultado<AntecedenteEducacionalRespuestaDto>> CrearEstudioAsync(
        int usuarioId, AntecedenteEducacionalDto dto, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<AntecedenteEducacionalRespuestaDto>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<AntecedenteEducacionalRespuestaDto>.NoEncontrado(MensajeSinPerfil);
        if (DetectorPii.Detectar(dto.Titulo, estado.NombreCompleto) is { } motivo)
            return Resultado<AntecedenteEducacionalRespuestaDto>.Invalido(nameof(dto.Titulo),
                $"El título {motivo}. El CV ciego no puede incluir datos personales.");

        var estudio = new AntecedenteEducacional
        {
            PerfilLaboralId = perfilId,
            Titulo = dto.Titulo.Trim(),
            NivelEducacional = dto.NivelEducacional,
            Institucion = dto.Institucion.Trim(),
            FechaInicio = dto.FechaInicio,
            FechaTermino = dto.FechaTermino,
            EnCurso = dto.EnCurso,
        };
        _db.AntecedentesEducacionales.Add(estudio);
        await _db.SaveChangesAsync(ct);
        await AuditarAsync(usuarioId, "Creacion", "Estudio", estudio.Id, adminId, ct);
        return Resultado<AntecedenteEducacionalRespuestaDto>.Ok(ARespuesta(estudio));
    }

    public async Task<Resultado<AntecedenteEducacionalRespuestaDto>> ActualizarEstudioAsync(
        int usuarioId, int id, AntecedenteEducacionalDto dto, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<AntecedenteEducacionalRespuestaDto>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<AntecedenteEducacionalRespuestaDto>.NoEncontrado(MensajeSinPerfil);
        if (DetectorPii.Detectar(dto.Titulo, estado.NombreCompleto) is { } motivo)
            return Resultado<AntecedenteEducacionalRespuestaDto>.Invalido(nameof(dto.Titulo),
                $"El título {motivo}. El CV ciego no puede incluir datos personales.");

        var estudio = await _db.AntecedentesEducacionales
            .SingleOrDefaultAsync(a => a.Id == id && a.PerfilLaboralId == perfilId, ct);
        if (estudio is null) return Resultado<AntecedenteEducacionalRespuestaDto>.NoEncontrado("No se encontró el antecedente educacional.");

        estudio.Titulo = dto.Titulo.Trim();
        estudio.NivelEducacional = dto.NivelEducacional;
        estudio.Institucion = dto.Institucion.Trim();
        estudio.FechaInicio = dto.FechaInicio;
        estudio.FechaTermino = dto.FechaTermino;
        estudio.EnCurso = dto.EnCurso;
        await _db.SaveChangesAsync(ct);
        await AuditarAsync(usuarioId, "Rectificacion", "Estudio", estudio.Id, adminId, ct);
        return Resultado<AntecedenteEducacionalRespuestaDto>.Ok(ARespuesta(estudio));
    }

    public async Task<Resultado<bool>> EliminarEstudioAsync(int usuarioId, int id, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<bool>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<bool>.NoEncontrado(MensajeSinPerfil);

        var estudio = await _db.AntecedentesEducacionales
            .SingleOrDefaultAsync(a => a.Id == id && a.PerfilLaboralId == perfilId, ct);
        if (estudio is null) return Resultado<bool>.NoEncontrado("No se encontró el antecedente educacional.");

        _db.AntecedentesEducacionales.Remove(estudio);
        await _db.SaveChangesAsync(ct);
        await AuditarAsync(usuarioId, "Eliminacion", "Estudio", estudio.Id, adminId, ct);
        return Resultado<bool>.Ok(true);
    }

    public async Task<Resultado<IReadOnlyList<ExperienciaLaboralRespuestaDto>>> ListarExperienciasAsync(
        int usuarioId, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<IReadOnlyList<ExperienciaLaboralRespuestaDto>>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<IReadOnlyList<ExperienciaLaboralRespuestaDto>>.NoEncontrado(MensajeSinPerfil);

        var experiencias = await _db.ExperienciasLaborales.AsNoTracking()
            .Where(a => a.PerfilLaboralId == perfilId)
            .OrderByDescending(a => a.FechaInicio).ThenByDescending(a => a.Id)
            .Select(a => ARespuesta(a))
            .ToListAsync(ct);
        await _auditoria.RegistrarCvAsync(usuarioId, adminId, "ConsultaPropia", "ExperienciasPerfil", perfilId.ToString(), ct);
        return Resultado<IReadOnlyList<ExperienciaLaboralRespuestaDto>>.Ok(experiencias);
    }

    public async Task<Resultado<ExperienciaLaboralRespuestaDto>> CrearExperienciaAsync(
        int usuarioId, ExperienciaLaboralDto dto, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<ExperienciaLaboralRespuestaDto>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<ExperienciaLaboralRespuestaDto>.NoEncontrado(MensajeSinPerfil);
        var errorPii = ValidarTextoVisible(dto.Cargo, dto.Empresa, dto.Descripcion, estado.NombreCompleto);
        if (errorPii is not null) return Resultado<ExperienciaLaboralRespuestaDto>.Invalido(errorPii.Value.Campo, errorPii.Value.Mensaje);

        var experiencia = new ExperienciaLaboral
        {
            PerfilLaboralId = perfilId,
            Cargo = dto.Cargo.Trim(),
            Empresa = dto.Empresa.Trim(),
            Descripcion = TextoOpcional(dto.Descripcion),
            FechaInicio = dto.FechaInicio,
            FechaTermino = dto.FechaTermino,
            ActualmenteTrabajando = dto.ActualmenteTrabajando,
        };
        _db.ExperienciasLaborales.Add(experiencia);
        await _db.SaveChangesAsync(ct);
        await AuditarAsync(usuarioId, "Creacion", "Experiencia", experiencia.Id, adminId, ct);
        return Resultado<ExperienciaLaboralRespuestaDto>.Ok(ARespuesta(experiencia));
    }

    public async Task<Resultado<ExperienciaLaboralRespuestaDto>> ActualizarExperienciaAsync(
        int usuarioId, int id, ExperienciaLaboralDto dto, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<ExperienciaLaboralRespuestaDto>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<ExperienciaLaboralRespuestaDto>.NoEncontrado(MensajeSinPerfil);
        var errorPii = ValidarTextoVisible(dto.Cargo, dto.Empresa, dto.Descripcion, estado.NombreCompleto);
        if (errorPii is not null) return Resultado<ExperienciaLaboralRespuestaDto>.Invalido(errorPii.Value.Campo, errorPii.Value.Mensaje);

        var experiencia = await _db.ExperienciasLaborales
            .SingleOrDefaultAsync(a => a.Id == id && a.PerfilLaboralId == perfilId, ct);
        if (experiencia is null) return Resultado<ExperienciaLaboralRespuestaDto>.NoEncontrado("No se encontró la experiencia laboral.");

        experiencia.Cargo = dto.Cargo.Trim();
        experiencia.Empresa = dto.Empresa.Trim();
        experiencia.Descripcion = TextoOpcional(dto.Descripcion);
        experiencia.FechaInicio = dto.FechaInicio;
        experiencia.FechaTermino = dto.FechaTermino;
        experiencia.ActualmenteTrabajando = dto.ActualmenteTrabajando;
        await _db.SaveChangesAsync(ct);
        await AuditarAsync(usuarioId, "Rectificacion", "Experiencia", experiencia.Id, adminId, ct);
        return Resultado<ExperienciaLaboralRespuestaDto>.Ok(ARespuesta(experiencia));
    }

    public async Task<Resultado<bool>> EliminarExperienciaAsync(int usuarioId, int id, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<bool>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<bool>.NoEncontrado(MensajeSinPerfil);

        var experiencia = await _db.ExperienciasLaborales
            .SingleOrDefaultAsync(a => a.Id == id && a.PerfilLaboralId == perfilId, ct);
        if (experiencia is null) return Resultado<bool>.NoEncontrado("No se encontró la experiencia laboral.");

        _db.ExperienciasLaborales.Remove(experiencia);
        await _db.SaveChangesAsync(ct);
        await AuditarAsync(usuarioId, "Eliminacion", "Experiencia", experiencia.Id, adminId, ct);
        return Resultado<bool>.Ok(true);
    }

    public async Task<Resultado<IReadOnlyList<CursoComplementarioRespuestaDto>>> ListarCursosAsync(
        int usuarioId, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<IReadOnlyList<CursoComplementarioRespuestaDto>>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<IReadOnlyList<CursoComplementarioRespuestaDto>>.NoEncontrado(MensajeSinPerfil);

        var cursos = await _db.CursosComplementarios.AsNoTracking()
            .Where(c => c.PerfilLaboralId == perfilId)
            .OrderByDescending(c => c.AnioObtencion).ThenBy(c => c.Id)
            .Select(c => ARespuesta(c))
            .ToListAsync(ct);
        await _auditoria.RegistrarCvAsync(usuarioId, adminId, "ConsultaPropia", "CursosPerfil", perfilId.ToString(), ct);
        return Resultado<IReadOnlyList<CursoComplementarioRespuestaDto>>.Ok(cursos);
    }

    public async Task<Resultado<CursoComplementarioRespuestaDto>> CrearCursoAsync(
        int usuarioId, CursoComplementarioDto dto, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<CursoComplementarioRespuestaDto>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<CursoComplementarioRespuestaDto>.NoEncontrado(MensajeSinPerfil);
        if (DetectorPii.Detectar(dto.Nombre, estado.NombreCompleto) is { } motivo)
            return Resultado<CursoComplementarioRespuestaDto>.Invalido(nameof(dto.Nombre),
                $"El nombre del curso {motivo}. El CV ciego no puede incluir datos personales.");

        var curso = new CursoComplementario
        {
            PerfilLaboralId = perfilId,
            Nombre = dto.Nombre.Trim(),
            AnioObtencion = dto.AnioObtencion,
        };
        _db.CursosComplementarios.Add(curso);
        await _db.SaveChangesAsync(ct);
        await AuditarAsync(usuarioId, "Creacion", "CursoComplementario", curso.Id, adminId, ct);
        return Resultado<CursoComplementarioRespuestaDto>.Ok(ARespuesta(curso));
    }

    public async Task<Resultado<CursoComplementarioRespuestaDto>> ActualizarCursoAsync(
        int usuarioId, int id, CursoComplementarioDto dto, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<CursoComplementarioRespuestaDto>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<CursoComplementarioRespuestaDto>.NoEncontrado(MensajeSinPerfil);
        if (DetectorPii.Detectar(dto.Nombre, estado.NombreCompleto) is { } motivo)
            return Resultado<CursoComplementarioRespuestaDto>.Invalido(nameof(dto.Nombre),
                $"El nombre del curso {motivo}. El CV ciego no puede incluir datos personales.");

        var curso = await _db.CursosComplementarios
            .SingleOrDefaultAsync(c => c.Id == id && c.PerfilLaboralId == perfilId, ct);
        if (curso is null) return Resultado<CursoComplementarioRespuestaDto>.NoEncontrado("No se encontró el curso complementario.");

        curso.Nombre = dto.Nombre.Trim();
        curso.AnioObtencion = dto.AnioObtencion;
        await _db.SaveChangesAsync(ct);
        await AuditarAsync(usuarioId, "Rectificacion", "CursoComplementario", curso.Id, adminId, ct);
        return Resultado<CursoComplementarioRespuestaDto>.Ok(ARespuesta(curso));
    }

    public async Task<Resultado<bool>> EliminarCursoAsync(int usuarioId, int id, CancellationToken ct = default, int? adminId = null)
    {
        var estado = await ObtenerEstadoPerfilAsync(usuarioId, ct);
        if (!estado.Habilitado) return Resultado<bool>.Prohibido(MensajeNoHabilitada);
        if (estado.PerfilId is not { } perfilId) return Resultado<bool>.NoEncontrado(MensajeSinPerfil);

        var curso = await _db.CursosComplementarios
            .SingleOrDefaultAsync(c => c.Id == id && c.PerfilLaboralId == perfilId, ct);
        if (curso is null) return Resultado<bool>.NoEncontrado("No se encontró el curso complementario.");

        _db.CursosComplementarios.Remove(curso);
        await _db.SaveChangesAsync(ct);
        await AuditarAsync(usuarioId, "Eliminacion", "CursoComplementario", curso.Id, adminId, ct);
        return Resultado<bool>.Ok(true);
    }

    private Task AuditarAsync(int usuarioId, string accion, string recurso, int recursoId, int? adminId, CancellationToken ct) =>
        _auditoria.RegistrarCvAsync(usuarioId, adminId, accion, recurso, recursoId.ToString(), ct);

    private async Task<EstadoPerfil> ObtenerEstadoPerfilAsync(int usuarioId, CancellationToken ct)
    {
        var usuario = await _db.Usuarios.AsNoTracking()
            .Where(u => u.Id == usuarioId && u.Activo && u.TipoUsuario == Roles.Vecino)
            .Select(u => new { u.NombreCompleto, PerfilId = (int?)u.PerfilLaboral!.Id })
            .SingleOrDefaultAsync(ct);
        return usuario is null
            ? new EstadoPerfil(false, null, string.Empty)
            : new EstadoPerfil(true, usuario.PerfilId, usuario.NombreCompleto);
    }

    private static (string Campo, string Mensaje)? ValidarTextoVisible(
        string cargo, string empresa, string? descripcion, string nombreCompleto)
    {
        if (DetectorPii.Detectar(cargo, nombreCompleto) is { } motivoCargo)
            return (nameof(ExperienciaLaboralDto.Cargo), $"El cargo {motivoCargo}. El CV ciego no puede incluir datos personales.");
        if (DetectorPii.Detectar(empresa, nombreCompleto) is { } motivoEmpresa)
            return (nameof(ExperienciaLaboralDto.Empresa), $"El nombre de empresa {motivoEmpresa}. El CV ciego no puede incluir datos personales.");
        if (descripcion is not null && DetectorPii.Detectar(descripcion, nombreCompleto) is { } motivoDescripcion)
            return (nameof(ExperienciaLaboralDto.Descripcion), $"La descripción {motivoDescripcion}. El CV ciego no puede incluir datos personales.");
        return null;
    }

    private static string? TextoOpcional(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static AntecedenteEducacionalRespuestaDto ARespuesta(AntecedenteEducacional a) =>
        new(a.Id, a.Titulo, a.NivelEducacional, a.Institucion, a.FechaInicio, a.FechaTermino, a.EnCurso);

    private static ExperienciaLaboralRespuestaDto ARespuesta(ExperienciaLaboral a) =>
        new(a.Id, a.Cargo, a.Empresa, a.Descripcion, a.FechaInicio, a.FechaTermino, a.ActualmenteTrabajando);

    private static CursoComplementarioRespuestaDto ARespuesta(CursoComplementario c) =>
        new(c.Id, c.Nombre, c.AnioObtencion);

    private sealed record EstadoPerfil(bool Habilitado, int? PerfilId, string NombreCompleto);
}
