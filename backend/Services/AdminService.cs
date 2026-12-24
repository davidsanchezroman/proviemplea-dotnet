using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public class AdminService : IAdminService
{
    private readonly ApplicationDbContext _db;
    private readonly IAlmacenamientoComprobantes _almacenamiento;
    private readonly TimeProvider _reloj;
    private readonly ILogger<AdminService> _logger;

    public AdminService(ApplicationDbContext db, IAlmacenamientoComprobantes almacenamiento, TimeProvider reloj, ILogger<AdminService> logger)
    {
        _db = db;
        _almacenamiento = almacenamiento;
        _reloj = reloj;
        _logger = logger;
    }

    // ---------------- Vecinos ----------------

    public async Task<PaginaDto<VecinoAdminDto>> ListarVecinosAsync(int adminId, string estado, int pagina, int tamanoPagina, CancellationToken ct = default)
    {
        var consulta = _db.Usuarios.AsNoTracking()
            .Where(u => u.TipoUsuario == Roles.Vecino);
        if (estado != "Todos")
            consulta = consulta.Where(u => u.EstadoValidacion == estado);
        var total = await consulta.CountAsync(ct);
        var filas = await consulta
            .OrderBy(u => u.FechaRegistro).ThenBy(u => u.Id)   // los más antiguos primero: se atienden por orden de llegada
            .Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina)
            .Select(u => new VecinoAdminDto(u.Id, u.Run, u.NombreCompleto, u.Email, u.Telefono, u.Comuna == null ? "No informada" : u.Comuna.Nombre,
                u.EstadoValidacion, u.Activo, u.FechaRegistro, u.ComprobantesResidencia.Count))
            .ToListAsync(ct);
        AuditarLecturas(adminId, "Vecino", filas.Select(f => f.Id), "RevisionOMIL");
        await _db.SaveChangesAsync(ct);
        return Pagina(filas, total, pagina, tamanoPagina);
    }

    public async Task<Resultado<VecinoDetalleAdminDto>> ObtenerVecinoAsync(int adminId, int vecinoId, CancellationToken ct = default)
    {
        var u = await _db.Usuarios.AsNoTracking()
            .Include(x => x.Comuna).Include(x => x.ComprobantesResidencia).Include(x => x.PerfilLaboral)
            .SingleOrDefaultAsync(x => x.Id == vecinoId && x.TipoUsuario == Roles.Vecino, ct);
        if (u is null) return Resultado<VecinoDetalleAdminDto>.NoEncontrado("No existe un vecino con ese id.");

        AuditarLecturas(adminId, "Vecino", [u.Id], "RevisionOMIL");
        await _db.SaveChangesAsync(ct);
        return Resultado<VecinoDetalleAdminDto>.Ok(new VecinoDetalleAdminDto(
            AVecino(u, u.Comuna?.Nombre ?? "No informada"),
            u.Direccion,
            u.PerfilLaboral is not null,
            u.ComprobantesResidencia.OrderByDescending(c => c.FechaCarga)
                .Select(c => new ComprobanteDto(c.Id, c.NombreArchivoOriginal, c.TipoContenido, c.TamanoBytes, c.FechaCarga)).ToList(),
            await HistorialAsync(TiposCuenta.Vecino, u.Id, ct),
            u.ComunaId,
            await ConsentimientoVigenteAsync(u.Id, TiposConsentimiento.DatosPersonales, ct),
            await ConsentimientoVigenteAsync(u.Id, TiposConsentimiento.InclusionLaboral, ct),
            await ConsentimientoVigenteAsync(u.Id, TiposConsentimiento.ContactoEmpresas, ct),
            u.CreadoPorAdminId is null ? null
                : await _db.Usuarios.Where(a => a.Id == u.CreadoPorAdminId).Select(a => a.NombreCompleto).SingleOrDefaultAsync(ct),
            await _db.Consentimientos.Where(c => c.UsuarioId == u.Id && c.Tipo == TiposConsentimiento.DatosPersonales && c.Respaldo != null)
                .OrderByDescending(c => c.Id).Select(c => c.Respaldo).FirstOrDefaultAsync(ct),
            AccesosCuenta.De(u)));
    }

    public async Task<Resultado<VecinoAdminDto>> CambiarEstadoVecinoAsync(int adminId, int vecinoId, CambiarEstadoDto dto, CancellationToken ct = default)
    {
        var u = await _db.Usuarios.Include(x => x.Comuna)
            .SingleOrDefaultAsync(x => x.Id == vecinoId && x.TipoUsuario == Roles.Vecino, ct);
        if (u is null) return Resultado<VecinoAdminDto>.NoEncontrado("No existe un vecino con ese id.");

        u.EstadoValidacion = dto.Estado;
        Auditar(adminId, TiposCuenta.Vecino, u.Id, dto);
        AgregarAuditoria(adminId, Roles.AdminOmil, "CambioEstado", "Vecino", u.Id.ToString(), "RevisionOMIL");
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Admin {AdminId} cambió el vecino {VecinoId} a {Estado}", adminId, u.Id, dto.Estado);
        var comprobantes = await _db.ComprobantesResidencia.CountAsync(c => c.UsuarioId == u.Id, ct);
        return Resultado<VecinoAdminDto>.Ok(AVecino(u, u.Comuna?.Nombre ?? "No informada", comprobantes));
    }

    // ---------------- Empresas ----------------

    public async Task<PaginaDto<EmpresaAdminDto>> ListarEmpresasAsync(int adminId, string estado, int pagina, int tamanoPagina, CancellationToken ct = default)
    {
        var consulta = _db.Empresas.AsNoTracking();
        if (estado != "Todos")
            consulta = consulta.Where(e => e.EstadoValidacion == estado);
        var total = await consulta.CountAsync(ct);
        var filas = await consulta
            .OrderBy(e => e.FechaRegistro).ThenBy(e => e.Id)
            .Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina)
            .Select(e => new EmpresaAdminDto(e.Id, e.RutEmpresa, e.RazonSocial, e.SectorIndustrial.Nombre, e.TipoEmpresa,
                e.DominioCorreo, e.Usuario.NombreCompleto, e.Usuario.Email!, e.EstadoValidacion, e.FechaRegistro, e.Miembros.Count))
            .ToListAsync(ct);
        AuditarLecturas(adminId, "Empresa", filas.Select(f => f.Id), "RevisionOMIL");
        await _db.SaveChangesAsync(ct);
        return Pagina(filas, total, pagina, tamanoPagina);
    }

    public async Task<Resultado<EmpresaDetalleAdminDto>> ObtenerEmpresaAsync(int adminId, int empresaId, CancellationToken ct = default)
    {
        var e = await _db.Empresas.AsNoTracking()
            .Include(x => x.SectorIndustrial).Include(x => x.Usuario).Include(x => x.Miembros).ThenInclude(m => m.Usuario)
            .SingleOrDefaultAsync(x => x.Id == empresaId, ct);
        if (e is null) return Resultado<EmpresaDetalleAdminDto>.NoEncontrado("No existe una empresa con ese id.");

        AuditarLecturas(adminId, "Empresa", [e.Id], "RevisionOMIL");
        await _db.SaveChangesAsync(ct);

        // Autores y respaldos de las altas presenciales (T-07).
        var usuarios = e.Miembros.Select(m => m.Usuario).Append(e.Usuario).ToList();
        var autorIds = usuarios.Select(u => u.CreadoPorAdminId).OfType<int>().Distinct().ToList();
        var autores = await _db.Usuarios.Where(u => autorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.NombreCompleto, ct);
        var ids = usuarios.Select(u => u.Id).ToList();
        var respaldos = (await _db.Consentimientos.AsNoTracking()
                .Where(c => ids.Contains(c.UsuarioId) && c.Respaldo != null).OrderBy(c => c.Id).ToListAsync(ct))
            .ToLookup(c => c.UsuarioId, c => c.Respaldo);
        string? Autor(Usuario u) => u.CreadoPorAdminId is { } id ? autores.GetValueOrDefault(id) : null;

        return Resultado<EmpresaDetalleAdminDto>.Ok(new EmpresaDetalleAdminDto(
            AEmpresa(e),
            e.Beneficios,
            e.Miembros.OrderBy(m => m.Rol).ThenBy(m => m.Usuario.NombreCompleto)
                .Select(m => new UsuarioEmpresaAdminDto(m.UsuarioId, m.Usuario.NombreCompleto, m.Usuario.Email!, m.Rol, m.Usuario.Activo, m.FechaAlta,
                    Autor(m.Usuario), respaldos[m.UsuarioId].LastOrDefault(), AccesosCuenta.De(m.Usuario)))
                .ToList(),
            await HistorialAsync(TiposCuenta.Empresa, e.Id, ct),
            e.SectorIndustrialId,
            e.ResenaEmpresa,
            e.ModalidadContratacion,
            e.Usuario.Telefono,
            Autor(e.Usuario)));
    }

    public async Task<Resultado<EmpresaAdminDto>> CambiarEstadoEmpresaAsync(int adminId, int empresaId, CambiarEstadoDto dto, CancellationToken ct = default)
    {
        var e = await _db.Empresas
            .Include(x => x.SectorIndustrial).Include(x => x.Usuario).Include(x => x.Miembros).ThenInclude(m => m.Usuario)
            .SingleOrDefaultAsync(x => x.Id == empresaId, ct);
        if (e is null) return Resultado<EmpresaAdminDto>.NoEncontrado("No existe una empresa con ese id.");

        // La validación de la empresa habilita (o bloquea) a todos sus usuarios.
        e.EstadoValidacion = dto.Estado;
        foreach (var miembro in e.Miembros)
            miembro.Usuario.EstadoValidacion = dto.Estado;
        Auditar(adminId, TiposCuenta.Empresa, e.Id, dto);
        AgregarAuditoria(adminId, Roles.AdminOmil, "CambioEstado", "Empresa", e.Id.ToString(), "RevisionOMIL");
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Admin {AdminId} cambió la empresa {EmpresaId} a {Estado}", adminId, e.Id, dto.Estado);
        return Resultado<EmpresaAdminDto>.Ok(AEmpresa(e));
    }

    // ---------------- Comprobantes ----------------

    public async Task<Resultado<ArchivoDto>> AbrirComprobanteAsync(int adminId, int comprobanteId, CancellationToken ct = default)
    {
        var c = await _db.ComprobantesResidencia.AsNoTracking().SingleOrDefaultAsync(x => x.Id == comprobanteId, ct);
        if (c is null) return Resultado<ArchivoDto>.NoEncontrado("No existe un comprobante con ese id.");

        AgregarAuditoria(adminId, Roles.AdminOmil, "ConsultaComprobante", "Comprobante", c.Id.ToString(), "ValidacionResidencia");
        await _db.SaveChangesAsync(ct);
        var stream = await _almacenamiento.AbrirLecturaAsync(c.RutaAlmacenamiento, ct);
        if (stream is null)
        {
            _logger.LogError("Falta el archivo del comprobante {ComprobanteId} en el almacenamiento", c.Id);
            return Resultado<ArchivoDto>.NoEncontrado("El archivo del comprobante no está disponible.");
        }
        return Resultado<ArchivoDto>.Ok(new ArchivoDto(stream, c.TipoContenido, c.NombreArchivoOriginal));
    }

    // ---------------- Auxiliares ----------------

    private void Auditar(int adminId, string tipo, int cuentaId, CambiarEstadoDto dto) =>
        _db.ValidacionesCuenta.Add(new ValidacionCuenta
        {
            TipoCuenta = tipo,
            CuentaId = cuentaId,
            EstadoNuevo = dto.Estado,
            Motivo = string.IsNullOrWhiteSpace(dto.Motivo) ? null : dto.Motivo.Trim(),
            AdminId = adminId,
            Fecha = _reloj.GetUtcNow().UtcDateTime,
        });

    private void AuditarLecturas(int adminId, string recurso, IEnumerable<int> ids, string finalidad)
    {
        foreach (var id in ids)
            AgregarAuditoria(adminId, Roles.AdminOmil, "Consulta", recurso, id.ToString(), finalidad);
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

    private Task<bool> ConsentimientoVigenteAsync(int usuarioId, string tipo, CancellationToken ct) =>
        _db.Consentimientos
            .Where(c => c.UsuarioId == usuarioId && c.Tipo == tipo)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .Select(c => c.Aceptado)
            .FirstOrDefaultAsync(ct);

    private async Task<IReadOnlyList<HistorialValidacionDto>> HistorialAsync(string tipo, int cuentaId, CancellationToken ct) =>
        await _db.ValidacionesCuenta.AsNoTracking()
            .Where(v => v.TipoCuenta == tipo && v.CuentaId == cuentaId)
            .OrderByDescending(v => v.Fecha).ThenByDescending(v => v.Id)
            .Select(v => new HistorialValidacionDto(v.EstadoNuevo, v.Motivo, v.Admin.NombreCompleto, v.Fecha))
            .ToListAsync(ct);

    private static VecinoAdminDto AVecino(Usuario u, string comuna, int? comprobantes = null) => new(
        u.Id, u.Run, u.NombreCompleto, u.Email, u.Telefono, comuna, u.EstadoValidacion, u.Activo, u.FechaRegistro,
        comprobantes ?? u.ComprobantesResidencia.Count);

    private static EmpresaAdminDto AEmpresa(Empresa e) => new(
        e.Id, e.RutEmpresa, e.RazonSocial, e.SectorIndustrial.Nombre, e.TipoEmpresa, e.DominioCorreo,
        e.Usuario.NombreCompleto, e.Usuario.Email!, e.EstadoValidacion, e.FechaRegistro, e.Miembros.Count);

    private static PaginaDto<T> Pagina<T>(IReadOnlyList<T> filas, int total, int pagina, int tamano) =>
        new(pagina, tamano, total, (int)Math.Ceiling(total / (double)tamano), filas);
}
