using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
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
        usuario.DebeCambiarClave = false;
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
        usuario.Email = email;
        AplicarContacto(usuario, dto.NombreCompleto, dto.Telefono, dto.Direccion, dto.ComunaId);
        AgregarAuditoria(usuarioId, usuario.TipoUsuario, "Rectificacion", "DatosPersonales", usuarioId.ToString(), "DerechosTitular");
        await _db.SaveChangesAsync(ct);
        return Resultado<DatosTitularDto>.Ok(ADatos(usuario));
    }

    /// <summary>
    /// Rectificación hecha por la OMIL a pedido del vecino (T-06): mismos campos y reglas que la del
    /// titular. Cambiar el RUN o el correo exige un motivo, que queda en el historial de la ficha (sin
    /// los valores, que son datos personales). Si cambia la comuna de un vecino aprobado, vuelve a Pendiente: la
    /// residencia se validó para la comuna anterior.
    /// </summary>
    public async Task<Resultado<bool>> RectificarPorOmilAsync(int adminId, int vecinoId, RectificarVecinoDto dto, CancellationToken ct = default)
    {
        var usuario = await _db.Usuarios.SingleOrDefaultAsync(u => u.Id == vecinoId && u.TipoUsuario == Roles.Vecino, ct);
        if (usuario is null) return Resultado<bool>.NoEncontrado("No existe un vecino con ese id.");
        if (!usuario.Activo) return Resultado<bool>.Prohibido("La cuenta está bloqueada para cambios.");
        if (!await _db.Comunas.AnyAsync(c => c.Id == dto.ComunaId, ct))
            return Resultado<bool>.Invalido(nameof(dto.ComunaId), "La comuna indicada no existe.");

        var run = dto.Run is null ? usuario.Run : RunChileno.Normalizar(dto.Run);
        if (run is null) return Resultado<bool>.Invalido(nameof(dto.Run), "El RUN no es válido.");
        var email = dto.Email is null ? usuario.Email : dto.Email.Trim().ToLowerInvariant();
        var (cambiaRun, cambiaEmail) = (run != usuario.Run, email != usuario.Email);
        if (cambiaRun || cambiaEmail)
        {
            var motivo = dto.Motivo?.Trim() ?? "";
            if (motivo.Length < 10)
                return Resultado<bool>.Invalido(nameof(dto.Motivo), "Para cambiar el RUN o el correo indica un motivo de al menos 10 caracteres.");
            if (await _db.Usuarios.AnyAsync(u => u.Id != vecinoId && (u.Run == run || (email != null && u.Email == email)), ct))
                return Resultado<bool>.Conflicto("El RUN o correo ya está asociado a otra cuenta.");

            usuario.Run = run;
            usuario.Email = email;
            var campos = cambiaRun && cambiaEmail ? "RUN y correo" : cambiaRun ? "RUN" : "Correo";
            _db.ValidacionesCuenta.Add(new ValidacionCuenta
            {
                TipoCuenta = TiposCuenta.Vecino,
                CuentaId = vecinoId,
                EstadoNuevo = usuario.EstadoValidacion,   // la corrección no cambia el estado
                Motivo = $"{PrefijoIdentidad}{campos}. {motivo}",
                AdminId = adminId,
                Fecha = _reloj.GetUtcNow().UtcDateTime,
            });
            AgregarAuditoria(adminId, Roles.AdminOmil, "Rectificacion", "IdentidadVecino", vecinoId.ToString(), "RectificacionOMIL");
        }

        // Una comuna antes vacía (NULL) también cuenta como cambio: es una residencia sin validar.
        var cambiaComuna = usuario.ComunaId != dto.ComunaId;
        AplicarContacto(usuario, dto.NombreCompleto, dto.Telefono, dto.Direccion, dto.ComunaId);
        AgregarAuditoria(adminId, Roles.AdminOmil, "Rectificacion", "DatosPersonales", vecinoId.ToString(), "RectificacionOMIL");
        if (cambiaComuna && usuario.EstadoValidacion == EstadosValidacion.Aprobada)
        {
            usuario.EstadoValidacion = EstadosValidacion.Pendiente;
            // Queda en el historial de la ficha (V25), como las decisiones de aprobar o rechazar.
            _db.ValidacionesCuenta.Add(new ValidacionCuenta
            {
                TipoCuenta = TiposCuenta.Vecino,
                CuentaId = vecinoId,
                EstadoNuevo = EstadosValidacion.Pendiente,
                Motivo = MotivoComunaRectificada,
                AdminId = adminId,
                Fecha = _reloj.GetUtcNow().UtcDateTime,
            });
            AgregarAuditoria(adminId, Roles.AdminOmil, "CambioEstado", "Vecino", vecinoId.ToString(), "RectificacionOMIL");
        }
        await _db.SaveChangesAsync(ct);
        return Resultado<bool>.Ok(true);
    }

    /// <summary>Inicio del motivo del historial cuando la OMIL corrige el RUN o el correo.</summary>
    public const string PrefijoIdentidad = "Corrección de la OMIL: ";

    /// <summary>Motivo del historial cuando la OMIL cambia la comuna de un vecino aprobado.</summary>
    public const string MotivoComunaRectificada = "Comuna rectificada por la OMIL: revalidar la residencia.";

    private static void AplicarContacto(Usuario usuario, string nombre, string? telefono, string? direccion, int comunaId)
    {
        usuario.NombreCompleto = nombre.Trim();
        usuario.Telefono = Limpiar(telefono);
        usuario.Direccion = Limpiar(direccion);
        usuario.ComunaId = comunaId;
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
