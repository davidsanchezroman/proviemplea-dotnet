using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public sealed class SolicitudTalentoService : ISolicitudTalentoService
{
    private const int MaximoCodigos = 50;
    public const string MotivoCierrePorContratacion =
        "Perfil no disponible: proceso finalizado en otra solicitud.";
    private readonly ApplicationDbContext _db;
    private readonly ILogger<SolicitudTalentoService> _logger;
    private readonly TimeProvider _reloj;

    public SolicitudTalentoService(
        ApplicationDbContext db, ILogger<SolicitudTalentoService> logger, TimeProvider reloj)
    {
        _db = db;
        _logger = logger;
        _reloj = reloj;
    }

    public async Task<Resultado<IReadOnlyList<SolicitudTalentoDto>>> CrearAsync(
        int usuarioId, CrearSolicitudesTalentoDto dto, CancellationToken ct = default)
    {
        var empresa = await _db.UsuariosEmpresa.AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId && m.Usuario.Activo)
            .Select(m => new { m.EmpresaId, m.Empresa.EstadoValidacion })
            .SingleOrDefaultAsync(ct);
        if (empresa is null || empresa.EstadoValidacion != EstadosValidacion.Aprobada)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Prohibido(
                "Tu empresa aún no ha sido aprobada por la OMIL. Podrás solicitar información cuando sea validada.");

        if (dto.CodigosTalento is null
            || dto.CodigosTalento.Count is < 1 or > MaximoCodigos
            || dto.CodigosTalento.Any(string.IsNullOrWhiteSpace))
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.CodigosTalento), "Incluye entre 1 y 50 códigos de talento válidos.");

        var codigos = dto.CodigosTalento.Select(c => c.Trim()).ToList();
        if (codigos.Distinct(StringComparer.Ordinal).Count() != codigos.Count)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.CodigosTalento), "No repitas códigos de talento en la misma solicitud.");

        var perfiles = new List<(string Codigo, int PerfilId)>(codigos.Count);
        foreach (var codigo in codigos)
        {
            if (!CodigoTalento.TryParse(codigo, out var perfilId))
                return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                    nameof(dto.CodigosTalento), "Incluye entre 1 y 50 códigos de talento válidos.");
            perfiles.Add((codigo, perfilId));
        }

        var disponibles = await _db.Vitrina.AsNoTracking()
            .Where(t => codigos.Contains(t.CodigoTalento))
            .Select(t => t.CodigoTalento)
            .ToListAsync(ct);
        if (disponibles.Count != codigos.Count)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Invalido(
                nameof(dto.CodigosTalento), "Uno o más talentos ya no están disponibles en la vitrina.");

        var perfilIds = perfiles.Select(p => p.PerfilId).ToList();
        var yaSolicitados = await _db.SolicitudesTalento.AsNoTracking()
            .AnyAsync(s => s.EmpresaId == empresa.EmpresaId
                && s.ProcesoActivo
                && perfilIds.Contains(s.PerfilLaboralId), ct);
        if (yaSolicitados)
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Conflicto(
                "Ya existe una solicitud activa para uno o más talentos seleccionados.");

        var ahora = _reloj.GetUtcNow();
        var solicitudes = perfiles.Select(p => new SolicitudTalento
        {
            EmpresaId = empresa.EmpresaId,
            PerfilLaboralId = p.PerfilId,
            Estado = EstadosSolicitudTalento.PendienteOmil,
            ProcesoActivo = true,
            FechaSolicitudUtc = ahora,
            Historial =
            [
                new HistorialEtapaSolicitud
                {
                    EstadoNuevo = EstadosSolicitudTalento.PendienteOmil,
                    ActorUsuarioId = usuarioId,
                    FechaUtc = ahora,
                },
            ],
        }).ToList();

        _db.SolicitudesTalento.AddRange(solicitudes);
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            _logger.LogWarning(ex,
                "Solicitud concurrente duplicada para empresa {EmpresaId}", empresa.EmpresaId);
            return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Conflicto(
                "Ya existe una solicitud activa para uno o más talentos seleccionados.");
        }

        var codigoPorPerfil = perfiles.ToDictionary(p => p.PerfilId, p => p.Codigo);
        var respuesta = solicitudes.Select(s => new SolicitudTalentoDto(
            s.Id,
            codigoPorPerfil[s.PerfilLaboralId],
            s.Estado,
            s.ProcesoActivo,
            s.FechaSolicitudUtc)).ToList();

        _logger.LogInformation(
            "Usuario {UsuarioId} registró {Cantidad} solicitudes de talento para la empresa {EmpresaId}",
            usuarioId, respuesta.Count, empresa.EmpresaId);

        return Resultado<IReadOnlyList<SolicitudTalentoDto>>.Ok(respuesta);
    }

    public async Task<Resultado<SolicitudTalentoAutorizadaDto>> AutorizarAsync(
        int adminId, int solicitudId, CancellationToken ct = default)
    {
        var solicitud = await _db.SolicitudesTalento
            .Include(s => s.PerfilLaboral)
            .SingleOrDefaultAsync(s => s.Id == solicitudId, ct);
        if (solicitud is null)
            return Resultado<SolicitudTalentoAutorizadaDto>.NoEncontrado(
                "No existe una solicitud de talento con ese id.");
        if (!solicitud.ProcesoActivo || solicitud.Estado != EstadosSolicitudTalento.PendienteOmil)
            return Resultado<SolicitudTalentoAutorizadaDto>.Conflicto(
                "La solicitud ya fue resuelta o el proceso ya no está activo.");
        if (solicitud.PerfilLaboral.FechaContratacionUtc is not null)
            return Resultado<SolicitudTalentoAutorizadaDto>.Conflicto(
                "No se puede autorizar la entrega: el talento ya fue contratado. Cierra la solicitud.");

        var vecinoHabilitado = await _db.Usuarios.AnyAsync(u =>
            u.Id == solicitud.PerfilLaboral.UsuarioId
            && u.TipoUsuario == Roles.Vecino
            && u.Activo
            && u.EstadoValidacion == EstadosValidacion.Aprobada, ct);
        if (!vecinoHabilitado)
            return Resultado<SolicitudTalentoAutorizadaDto>.Conflicto(
                "No se puede autorizar la entrega: el perfil ya no está habilitado en la vitrina.");

        var consentimientoVigente = await _db.Consentimientos
            .Where(c => c.UsuarioId == solicitud.PerfilLaboral.UsuarioId
                && c.Tipo == TiposConsentimiento.DatosPersonales)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .Select(c => (bool?)c.Aceptado)
            .FirstOrDefaultAsync(ct);
        if (consentimientoVigente != true)
            return Resultado<SolicitudTalentoAutorizadaDto>.Conflicto(
                "No se puede autorizar la entrega: el vecino no tiene consentimiento vigente para mostrar sus datos.");

        var ahora = _reloj.GetUtcNow();
        solicitud.Estado = EstadosSolicitudTalento.Autorizada;
        solicitud.FechaAutorizacionUtc = ahora;
        _db.HistorialEtapasSolicitud.Add(new HistorialEtapaSolicitud
        {
            SolicitudTalentoId = solicitud.Id,
            EstadoAnterior = EstadosSolicitudTalento.PendienteOmil,
            EstadoNuevo = EstadosSolicitudTalento.Autorizada,
            ActorUsuarioId = adminId,
            FechaUtc = ahora,
        });
        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = adminId,
            ActorRol = Roles.AdminOmil,
            Accion = "AutorizacionCvCiego",
            Recurso = "SolicitudTalento",
            RecursoId = solicitud.Id.ToString(),
            Finalidad = "EntregaCvCiegoOMIL",
            FechaUtc = ahora.UtcDateTime,
        });

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Autorización concurrente de la solicitud {SolicitudId}", solicitudId);
            return Resultado<SolicitudTalentoAutorizadaDto>.Conflicto(
                "La solicitud fue modificada por otro administrador. Actualiza su estado e inténtalo nuevamente.");
        }

        var codigo = CodigoTalento.Formatear(solicitud.PerfilLaboralId);
        _logger.LogInformation(
            "Admin {AdminId} autorizó la entrega del CV ciego para la solicitud {SolicitudId}",
            adminId, solicitud.Id);
        return Resultado<SolicitudTalentoAutorizadaDto>.Ok(new SolicitudTalentoAutorizadaDto(
            solicitud.Id, codigo, solicitud.Estado, solicitud.ProcesoActivo, ahora));
    }

    public async Task<Resultado<SolicitudTalentoEtapaDto>> CambiarEtapaAsync(
        int adminId, int solicitudId, CambiarEtapaSolicitudDto dto, CancellationToken ct = default)
    {
        var solicitud = await _db.SolicitudesTalento
            .Include(s => s.PerfilLaboral)
            .SingleOrDefaultAsync(s => s.Id == solicitudId, ct);
        if (solicitud is null)
            return Resultado<SolicitudTalentoEtapaDto>.NoEncontrado(
                "No existe una solicitud de talento con ese id.");

        var anterior = solicitud.Estado;
        var nuevo = dto.Estado;
        if (!TransicionesSolicitudTalento.EsValida(anterior, nuevo))
            return Resultado<SolicitudTalentoEtapaDto>.Conflicto(
                $"No se puede pasar de \"{anterior}\" a \"{nuevo}\".");

        var motivo = string.IsNullOrWhiteSpace(dto.Motivo) ? null : dto.Motivo.Trim();
        if (TransicionesSolicitudTalento.RequiereMotivo(nuevo) && (motivo is null || motivo.Length < 10))
            return Resultado<SolicitudTalentoEtapaDto>.Invalido(
                nameof(dto.Motivo), "Indica el motivo (al menos 10 caracteres).");

        var ahora = _reloj.GetUtcNow();
        var cerradas = 0;
        // La OMIL registra un hecho ya ocurrido: no se revalida al vecino (eso se hizo al autorizar).
        // Una solicitud creada justo entre esta lectura y el guardado quedaría activa sobre un perfil
        // contratado; no puede autorizarse (409 en AutorizarAsync) y la OMIL la cierra desde el listado.
        if (nuevo == EstadosSolicitudTalento.Contratado)
        {
            if (solicitud.PerfilLaboral.FechaContratacionUtc is not null)
                return Resultado<SolicitudTalentoEtapaDto>.Conflicto(
                    "El talento ya figura como contratado en otro proceso.");

            solicitud.PerfilLaboral.FechaContratacionUtc = ahora;
            var otras = await _db.SolicitudesTalento
                .Where(s => s.PerfilLaboralId == solicitud.PerfilLaboralId
                    && s.Id != solicitud.Id && s.ProcesoActivo)
                .ToListAsync(ct);
            foreach (var otra in otras)
            {
                _db.HistorialEtapasSolicitud.Add(new HistorialEtapaSolicitud
                {
                    SolicitudTalentoId = otra.Id,
                    EstadoAnterior = otra.Estado,
                    EstadoNuevo = EstadosSolicitudTalento.Cerrada,
                    ActorUsuarioId = adminId,
                    Motivo = MotivoCierrePorContratacion,
                    FechaUtc = ahora,
                });
                otra.Estado = EstadosSolicitudTalento.Cerrada;
                otra.ProcesoActivo = false;
            }
            cerradas = otras.Count;
        }

        solicitud.Estado = nuevo;
        solicitud.ProcesoActivo = !TransicionesSolicitudTalento.EsFinal(nuevo);
        _db.HistorialEtapasSolicitud.Add(new HistorialEtapaSolicitud
        {
            SolicitudTalentoId = solicitud.Id,
            EstadoAnterior = anterior,
            EstadoNuevo = nuevo,
            ActorUsuarioId = adminId,
            Motivo = motivo,
            FechaUtc = ahora,
        });

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "Cambio de etapa concurrente de la solicitud {SolicitudId}", solicitudId);
            return Resultado<SolicitudTalentoEtapaDto>.Conflicto(
                "La solicitud fue modificada por otro administrador. Actualiza su estado e inténtalo nuevamente.");
        }

        _logger.LogInformation(
            "Admin {AdminId} cambió la solicitud {SolicitudId} de {Anterior} a {Nuevo}; cerradas por contratación: {Cerradas}",
            adminId, solicitud.Id, anterior, nuevo, cerradas);
        return Resultado<SolicitudTalentoEtapaDto>.Ok(new SolicitudTalentoEtapaDto(
            solicitud.Id, CodigoTalento.Formatear(solicitud.PerfilLaboralId), solicitud.Estado,
            solicitud.ProcesoActivo, ahora, cerradas));
    }

    public async Task<Resultado<PaginaDto<SolicitudTalentoAdminDto>>> ListarDeEmpresaAsync(
        int usuarioId, string? estado, int pagina, int tamanoPagina, CancellationToken ct = default)
    {
        var empresaId = await _db.UsuariosEmpresa.AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId && m.Usuario.Activo
                && m.Empresa.EstadoValidacion == EstadosValidacion.Aprobada)
            .Select(m => (int?)m.EmpresaId)
            .SingleOrDefaultAsync(ct);
        if (empresaId is null)
            return Resultado<PaginaDto<SolicitudTalentoAdminDto>>.Prohibido(
                "Tu empresa aún no ha sido aprobada por la OMIL.");

        return Resultado<PaginaDto<SolicitudTalentoAdminDto>>.Ok(
            await ListarAsync(estado, pagina, tamanoPagina, ct, empresaId));
    }

    public async Task<PaginaDto<SolicitudTalentoAdminDto>> ListarAsync(
        string? estado, int pagina, int tamanoPagina, CancellationToken ct = default, int? empresaId = null)
    {
        var consulta = _db.SolicitudesTalento.AsNoTracking();
        if (empresaId is not null)
            consulta = consulta.Where(s => s.EmpresaId == empresaId);
        if (!string.IsNullOrEmpty(estado))
            consulta = consulta.Where(s => s.Estado == estado);

        var total = await consulta.CountAsync(ct);
        // La OMIL atiende por orden de llegada; la empresa ve primero sus solicitudes más recientes.
        consulta = empresaId is null
            ? consulta.OrderBy(s => s.FechaSolicitudUtc).ThenBy(s => s.Id)
            : consulta.OrderByDescending(s => s.FechaSolicitudUtc).ThenByDescending(s => s.Id);
        var filas = await consulta
            .Skip((pagina - 1) * tamanoPagina).Take(tamanoPagina)
            .Select(s => new
            {
                s.Id,
                s.PerfilLaboralId,
                s.EmpresaId,
                s.Empresa.RazonSocial,
                s.Estado,
                s.ProcesoActivo,
                s.FechaSolicitudUtc,
                s.FechaAutorizacionUtc,
                UltimoCambio = s.Historial.Max(h => (DateTimeOffset?)h.FechaUtc),
            })
            .ToListAsync(ct);

        var resultados = filas.Select(f => new SolicitudTalentoAdminDto(
            f.Id, CodigoTalento.Formatear(f.PerfilLaboralId), f.EmpresaId, f.RazonSocial, f.Estado,
            f.ProcesoActivo, f.FechaSolicitudUtc, f.FechaAutorizacionUtc,
            f.UltimoCambio ?? f.FechaSolicitudUtc)).ToList();
        return new PaginaDto<SolicitudTalentoAdminDto>(
            pagina, tamanoPagina, total, (int)Math.Ceiling(total / (double)tamanoPagina), resultados);
    }

    public async Task<Resultado<SolicitudTalentoDetalleAdminDto>> ObtenerAsync(
        int solicitudId, CancellationToken ct = default)
    {
        var fila = await _db.SolicitudesTalento.AsNoTracking()
            .Where(s => s.Id == solicitudId)
            .Select(s => new
            {
                s.Id,
                s.PerfilLaboralId,
                s.EmpresaId,
                s.Empresa.RazonSocial,
                s.Estado,
                s.ProcesoActivo,
                s.FechaSolicitudUtc,
                s.FechaAutorizacionUtc,
            })
            .SingleOrDefaultAsync(ct);
        if (fila is null)
            return Resultado<SolicitudTalentoDetalleAdminDto>.NoEncontrado(
                "No existe una solicitud de talento con ese id.");

        var historial = await _db.HistorialEtapasSolicitud.AsNoTracking()
            .Where(h => h.SolicitudTalentoId == solicitudId)
            .OrderBy(h => h.FechaUtc).ThenBy(h => h.Id)
            .Select(h => new EtapaSolicitudDto(h.EstadoAnterior, h.EstadoNuevo, h.Motivo, h.FechaUtc))
            .ToListAsync(ct);

        var solicitud = new SolicitudTalentoAdminDto(
            fila.Id, CodigoTalento.Formatear(fila.PerfilLaboralId), fila.EmpresaId,
            fila.RazonSocial, fila.Estado, fila.ProcesoActivo, fila.FechaSolicitudUtc,
            fila.FechaAutorizacionUtc,
            historial.Count > 0 ? historial[^1].FechaUtc : fila.FechaSolicitudUtc);
        return Resultado<SolicitudTalentoDetalleAdminDto>.Ok(new SolicitudTalentoDetalleAdminDto(solicitud, historial));
    }

    public async Task<Resultado<TalentoDto>> ObtenerCvCiegoAsync(
        int usuarioId, int solicitudId, CancellationToken ct = default)
    {
        var membresia = await _db.UsuariosEmpresa.AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId && m.Usuario.Activo
                && m.Empresa.EstadoValidacion == EstadosValidacion.Aprobada)
            .Select(m => new
            {
                m.EmpresaId,
                ConsentimientoVigente = _db.Consentimientos
                    .Where(c => c.UsuarioId == usuarioId && c.Tipo == TiposConsentimiento.DatosPersonales)
                    .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
                    .Select(c => c.Aceptado).FirstOrDefault(),
            })
            .SingleOrDefaultAsync(ct);
        if (membresia is null)
            return Resultado<TalentoDto>.Prohibido(
                "Tu empresa aún no ha sido aprobada por la OMIL.");
        if (!membresia.ConsentimientoVigente)
            return Resultado<TalentoDto>.Prohibido(
                "Tu cuenta no tiene consentimiento vigente para acceder al CV ciego.");

        var solicitud = await _db.SolicitudesTalento.AsNoTracking()
            .Where(s => s.Id == solicitudId && s.EmpresaId == membresia.EmpresaId)
            .Select(s => new
            {
                s.Estado,
                s.ProcesoActivo,
                s.PerfilLaboral.UsuarioId,
                s.PerfilLaboralId,
                s.PerfilLaboral.Usuario.Activo,
                s.PerfilLaboral.Usuario.TipoUsuario,
                s.PerfilLaboral.Usuario.EstadoValidacion,
            })
            .SingleOrDefaultAsync(ct);
        if (solicitud is null)
            return Resultado<TalentoDto>.NoEncontrado(
                "No existe una solicitud de talento de esta empresa con ese id.");
        // Solo en "Autorizada": desde la entrevista la intermediación la lleva la OMIL.
        if (!solicitud.ProcesoActivo)
            return Resultado<TalentoDto>.Prohibido(
                "El proceso de esta solicitud ya finalizó; el CV ciego ya no está disponible.");
        if (solicitud.Estado != EstadosSolicitudTalento.Autorizada)
            return Resultado<TalentoDto>.Prohibido(
                "La OMIL no tiene autorizada la entrega del CV ciego para esta solicitud en su etapa actual.");
        if (!solicitud.Activo || solicitud.TipoUsuario != Roles.Vecino
            || solicitud.EstadoValidacion != EstadosValidacion.Aprobada)
            return Resultado<TalentoDto>.Prohibido(
                "El perfil ya no está habilitado para compartir información.");

        var consentimientoVigente = await _db.Consentimientos.AsNoTracking()
            .Where(c => c.UsuarioId == solicitud.UsuarioId && c.Tipo == TiposConsentimiento.DatosPersonales)
            .OrderByDescending(c => c.FechaUtc).ThenByDescending(c => c.Id)
            .Select(c => (bool?)c.Aceptado)
            .FirstOrDefaultAsync(ct);
        if (consentimientoVigente != true)
            return Resultado<TalentoDto>.Prohibido(
                "El vecino ya no tiene consentimiento vigente para mostrar el CV ciego.");

        var cvCiego = await _db.Vitrina.AsNoTracking()
            .SingleOrDefaultAsync(t => t.CodigoTalento == CodigoTalento.Formatear(solicitud.PerfilLaboralId), ct);
        if (cvCiego is null)
            return Resultado<TalentoDto>.Prohibido(
                "El perfil ya no está habilitado para mostrar información.");

        _db.AuditoriaAccesoDatos.Add(new AuditoriaAccesoDatos
        {
            ActorUsuarioId = usuarioId,
            ActorRol = Roles.Empresa,
            Accion = "EntregaCvCiego",
            Recurso = "SolicitudTalento",
            RecursoId = solicitudId.ToString(),
            Finalidad = "IntermediacionOMIL",
            FechaUtc = _reloj.GetUtcNow().UtcDateTime,
        });
        await _db.SaveChangesAsync(ct);

        return Resultado<TalentoDto>.Ok(TalentoVitrinaMapper.ADto(cvCiego));
    }
}
