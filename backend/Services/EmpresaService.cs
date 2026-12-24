using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Validation;

namespace ProviEmplea.Services;

public class EmpresaService : IEmpresaService
{
    private const string MensajeCuentaExistente = "Ya existe una cuenta registrada con ese RUN o correo.";
    private const string MensajeSinEmpresa = "Tu usuario no está asociado a una empresa activa.";
    private const string MensajeSoloAdministrador = "Solo el administrador de la empresa puede realizar esta acción.";

    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher<Usuario> _hasher;
    private readonly PrivacidadOptions _privacidad;
    private readonly TimeProvider _reloj;
    private readonly ILogger<EmpresaService> _logger;
    private readonly IAlmacenamientoComprobantes _almacenamiento;

    public const long TamanoMaximoLogo = 1024 * 1024;

    public EmpresaService(
        ApplicationDbContext db,
        IPasswordHasher<Usuario> hasher,
        IOptions<PrivacidadOptions> privacidad,
        TimeProvider reloj,
        ILogger<EmpresaService> logger,
        IAlmacenamientoComprobantes almacenamiento)
    {
        _almacenamiento = almacenamiento;
        _db = db;
        _hasher = hasher;
        _privacidad = privacidad.Value;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<Resultado<RegistroEmpresaRespuestaDto>> RegistrarAsync(RegistroEmpresaDto dto, CancellationToken ct = default)
    {
        if (!dto.AceptaTratamientoDatos)
            return Resultado<RegistroEmpresaRespuestaDto>.Invalido(nameof(dto.AceptaTratamientoDatos),
                "El representante debe aceptar la autorización de tratamiento de datos para registrar la empresa.");

        var alta = await PrepararAltaAsync(dto, EstadosValidacion.Pendiente, "RegistroEmpresa", null, ct);
        if (!alta.Exito) return new(null, alta.Error, alta.Campo, alta.Mensaje);
        var empresa = alta.Valor!;
        var representante = empresa.Usuario;
        representante.PasswordHash = _hasher.HashPassword(representante, dto.Password);

        if (!await GuardarAsync(ct))
            return Resultado<RegistroEmpresaRespuestaDto>.Conflicto(MensajeCuentaExistente);

        _logger.LogInformation("Empresa {EmpresaId} registrada por el usuario {UsuarioId}", empresa.Id, representante.Id);
        return Resultado<RegistroEmpresaRespuestaDto>.Ok(new RegistroEmpresaRespuestaDto(
            empresa.Id, representante.Id, empresa.RazonSocial, empresa.EstadoValidacion,
            "Registro recibido. La OMIL validará la empresa antes de habilitar la búsqueda de talentos."));
    }

    public async Task<Resultado<AccesoEntregadoDto>> CrearPorOmilAsync(int adminId, AltaEmpresaOmilDto dto, CancellationToken ct = default)
    {
        var alta = await PrepararAltaAsync(
            dto, EstadosValidacion.Aprobada, VecinoService.OrigenPresencial, dto.RespaldoConsentimiento.Trim(), ct);
        if (!alta.Exito) return new(null, alta.Error, alta.Campo, alta.Mensaje);
        var empresa = alta.Valor!;
        empresa.Usuario.CreadoPorAdminId = adminId;
        var clave = ClaveTemporal.Asignar(empresa.Usuario, _hasher);

        if (!await GuardarAsync(ct))
            return Resultado<AccesoEntregadoDto>.Conflicto(MensajeCuentaExistente);

        // Necesitan el id ya asignado. El autor quedó guardado con la cuenta (CreadoPorAdminId).
        _db.ValidacionesCuenta.Add(new ValidacionCuenta
        {
            TipoCuenta = TiposCuenta.Empresa,
            CuentaId = empresa.Id,
            EstadoNuevo = EstadosValidacion.Aprobada,
            Motivo = VecinoService.MotivoAltaPresencial,
            AdminId = adminId,
            Fecha = _reloj.GetUtcNow().UtcDateTime,
        });
        AgregarAuditoria(adminId, Roles.AdminOmil, "Creacion", "Empresa", empresa.Id.ToString(), VecinoService.OrigenPresencial);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Admin {AdminId} creó la empresa {EmpresaId} en atención presencial", adminId, empresa.Id);
        return Resultado<AccesoEntregadoDto>.Ok(new AccesoEntregadoDto(empresa.Id, empresa.Usuario.Email, clave));
    }

    public async Task<Resultado<AccesoEntregadoDto>> CrearUsuarioPorOmilAsync(
        int adminId, int empresaId, AltaUsuarioEmpresaOmilDto dto, CancellationToken ct = default)
    {
        // No se exige que el representante siga activo: si dejó la empresa, hace falta otro administrador.
        var empresa = await _db.Empresas.AsNoTracking().Include(e => e.Usuario).SingleOrDefaultAsync(e => e.Id == empresaId, ct);
        if (empresa is null) return Resultado<AccesoEntregadoDto>.NoEncontrado("No existe una empresa con ese id.");
        if (empresa.EstadoValidacion != EstadosValidacion.Aprobada)
            return Resultado<AccesoEntregadoDto>.Conflicto("La empresa debe estar aprobada para crear usuarios.");

        var alta = await PrepararMiembroAsync(empresa, dto, dto.Rol, empresa.Usuario.ComunaId,
            VecinoService.OrigenPresencial, dto.RespaldoConsentimiento.Trim(), ct);
        if (!alta.Exito) return new(null, alta.Error, alta.Campo, alta.Mensaje);
        var usuario = alta.Valor!.Usuario;
        usuario.CreadoPorAdminId = adminId;
        var clave = ClaveTemporal.Asignar(usuario, _hasher);

        if (!await GuardarAsync(ct))
            return Resultado<AccesoEntregadoDto>.Conflicto(MensajeCuentaExistente);

        // Necesita el id ya asignado. El autor quedó guardado con la cuenta (CreadoPorAdminId).
        AgregarAuditoria(adminId, Roles.AdminOmil, "AltaMiembro", "Usuario", usuario.Id.ToString(), VecinoService.OrigenPresencial);
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} creó al usuario {UsuarioId} en la empresa {EmpresaId} en atención presencial",
            adminId, usuario.Id, empresaId);
        return Resultado<AccesoEntregadoDto>.Ok(new AccesoEntregadoDto(usuario.Id, usuario.Email, clave));
    }

    public async Task<Resultado<AccesoEntregadoDto>> EntregarAccesoAsync(int adminId, int empresaId, int usuarioId, CancellationToken ct = default)
    {
        var usuario = await _db.UsuariosEmpresa.Where(m => m.EmpresaId == empresaId && m.UsuarioId == usuarioId)
            .Select(m => m.Usuario).SingleOrDefaultAsync(ct);
        if (usuario is null) return Resultado<AccesoEntregadoDto>.NoEncontrado("No existe ese usuario en la empresa.");
        if (!usuario.Activo) return Resultado<AccesoEntregadoDto>.Prohibido("La cuenta está bloqueada para cambios.");
        // Con clave propia no se reemplaza: permitiría a un ejecutivo entrar a la cuenta de otro.
        if (usuario.PasswordHash is not null && !usuario.DebeCambiarClave)
            return Resultado<AccesoEntregadoDto>.Conflicto("La persona ya tiene su propia contraseña.");

        var clave = ClaveTemporal.Asignar(usuario, _hasher);
        AgregarAuditoria(adminId, Roles.AdminOmil, "EntregaAcceso", "Credenciales", usuario.Id.ToString(), VecinoService.OrigenPresencial);
        await _db.SaveChangesAsync(ct);
        return Resultado<AccesoEntregadoDto>.Ok(new AccesoEntregadoDto(usuario.Id, usuario.Email, clave));
    }

    /// <summary>
    /// Valida y agrega al contexto la empresa con su representante como administrador: las mismas reglas
    /// en el registro en línea y en el alta presencial. Falta asignar la clave y guardar.
    /// </summary>
    private async Task<Resultado<Empresa>> PrepararAltaAsync(
        EmpresaNuevaDto dto, string estado, string origen, string? respaldo, CancellationToken ct)
    {
        var run = RunChileno.Normalizar(dto.Run)!;
        var rutEmpresa = RunChileno.Normalizar(dto.RutEmpresa)!;
        var email = dto.Email.Trim().ToLowerInvariant();

        if (!await _db.Comunas.AnyAsync(c => c.Id == dto.ComunaId, ct))
            return Resultado<Empresa>.Invalido(nameof(dto.ComunaId), "La comuna indicada no existe.");
        if (!await _db.CategoriasEmpleo.AnyAsync(c => c.Id == dto.SectorIndustrialId, ct))
            return Resultado<Empresa>.Invalido(nameof(dto.SectorIndustrialId), "El rubro indicado no existe.");

        // El RUT de una empresa es público: se puede informar que ya está registrada.
        if (await _db.Empresas.AnyAsync(e => e.RutEmpresa == rutEmpresa, ct))
            return Resultado<Empresa>.Conflicto("Ya existe una empresa registrada con ese RUT.");
        if (await _db.Usuarios.AnyAsync(u => u.Run == run || u.Email == email, ct))
            return Resultado<Empresa>.Conflicto(MensajeCuentaExistente);

        var representante = new Usuario
        {
            Run = run,
            NombreCompleto = dto.NombreCompleto.Trim(),
            Email = email,
            Telefono = Limpiar(dto.Telefono),
            ComunaId = dto.ComunaId,
            TipoUsuario = Roles.Empresa,
            EstadoValidacion = estado,
        };
        representante.Consentimientos.Add(ConsentimientoFactory.Crear(
            representante, TiposConsentimiento.DatosPersonales, true, origen, _privacidad, _reloj.GetUtcNow(), respaldo));

        var empresa = new Empresa
        {
            Usuario = representante,
            RutEmpresa = rutEmpresa,
            RazonSocial = dto.RazonSocial.Trim(),
            SectorIndustrialId = dto.SectorIndustrialId,
            TipoEmpresa = dto.TipoEmpresa,
            Beneficios = Limpiar(dto.Beneficios),
            DominioCorreo = CorreoCorporativo.Dominio(email),
            EstadoValidacion = estado,
        };
        empresa.Miembros.Add(new UsuarioEmpresa { Usuario = representante, Rol = RolesEmpresa.Administrador });
        _db.Empresas.Add(empresa);
        return Resultado<Empresa>.Ok(empresa);
    }

    /// <summary>
    /// Valida y agrega al contexto un usuario de una empresa existente: las mismas reglas si lo suma su
    /// administrador o la OMIL. Falta asignar la clave y guardar.
    /// </summary>
    private async Task<Resultado<UsuarioEmpresa>> PrepararMiembroAsync(
        Empresa empresa, MiembroNuevoDto dto, string rol, int? comunaId, string origen, string? respaldo, CancellationToken ct)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        if (empresa.DominioCorreo is null || CorreoCorporativo.Dominio(email) != empresa.DominioCorreo)
            return Resultado<UsuarioEmpresa>.Invalido(nameof(dto.Email),
                $"El correo debe ser del dominio de la empresa (@{empresa.DominioCorreo}).");

        var run = RunChileno.Normalizar(dto.Run)!;
        if (await _db.Usuarios.AnyAsync(u => u.Run == run || u.Email == email, ct))
            return Resultado<UsuarioEmpresa>.Conflicto(MensajeCuentaExistente);

        var usuario = new Usuario
        {
            Run = run,
            NombreCompleto = dto.NombreCompleto.Trim(),
            Email = email,
            Telefono = Limpiar(dto.Telefono),
            ComunaId = comunaId,
            TipoUsuario = Roles.Empresa,
            EstadoValidacion = empresa.EstadoValidacion,
        };
        usuario.Consentimientos.Add(ConsentimientoFactory.Crear(
            usuario, TiposConsentimiento.DatosPersonales, true, origen, _privacidad, _reloj.GetUtcNow(), respaldo));
        var membresia = new UsuarioEmpresa { Usuario = usuario, EmpresaId = empresa.Id, Rol = rol };
        _db.UsuariosEmpresa.Add(membresia);
        return Resultado<UsuarioEmpresa>.Ok(membresia);
    }

    public async Task<Resultado<EmpresaPerfilDto>> ObtenerAsync(int usuarioId, CancellationToken ct = default)
    {
        var membresia = await MembresiaAsync(usuarioId, ct);
        if (membresia is null) return Resultado<EmpresaPerfilDto>.NoEncontrado(MensajeSinEmpresa);
        AgregarAuditoria(usuarioId, membresia.Rol, "ConsultaPropia", "Empresa", membresia.EmpresaId.ToString(), "GestionCuenta");
        await _db.SaveChangesAsync(ct);
        return Resultado<EmpresaPerfilDto>.Ok(APerfil(membresia));
    }

    public async Task<Resultado<EmpresaPerfilDto>> ActualizarAsync(int usuarioId, ActualizarEmpresaDto dto, CancellationToken ct = default)
    {
        var membresia = await MembresiaAsync(usuarioId, ct, rastrear: true);
        if (membresia is null) return Resultado<EmpresaPerfilDto>.NoEncontrado(MensajeSinEmpresa);
        if (membresia.Rol != RolesEmpresa.Administrador) return Resultado<EmpresaPerfilDto>.Prohibido(MensajeSoloAdministrador);

        if (!await AplicarAsync(membresia.Empresa, dto, ct))
            return Resultado<EmpresaPerfilDto>.Invalido(nameof(dto.SectorIndustrialId), MensajeRubroInexistente);
        AgregarAuditoria(usuarioId, membresia.Rol, "Rectificacion", "Empresa", membresia.EmpresaId.ToString(), "GestionCuenta");
        await _db.SaveChangesAsync(ct);

        return Resultado<EmpresaPerfilDto>.Ok(APerfil(membresia));
    }

    /// <summary>
    /// La OMIL corrige el perfil de una empresa a su pedido (T-06): los mismos campos que edita su
    /// administrador; nunca el RUT, los correos ni el estado de validación.
    /// </summary>
    public async Task<Resultado<bool>> RectificarPorOmilAsync(int adminId, int empresaId, ActualizarEmpresaDto dto, CancellationToken ct = default)
    {
        var empresa = await _db.Empresas.Include(e => e.Usuario).SingleOrDefaultAsync(e => e.Id == empresaId, ct);
        if (empresa is null) return Resultado<bool>.NoEncontrado("No existe una empresa con ese id.");
        // Igual que con el vecino: una cuenta desactivada (p. ej. con anonimización pedida) no se edita.
        if (!empresa.Usuario.Activo) return Resultado<bool>.Prohibido("La cuenta está bloqueada para cambios.");
        if (!await AplicarAsync(empresa, dto, ct))
            return Resultado<bool>.Invalido(nameof(dto.SectorIndustrialId), MensajeRubroInexistente);
        AgregarAuditoria(adminId, Roles.AdminOmil, "Rectificacion", "Empresa", empresaId.ToString(), "RectificacionOMIL");
        await _db.SaveChangesAsync(ct);
        return Resultado<bool>.Ok(true);
    }

    private const string MensajeRubroInexistente = "El rubro indicado no existe.";

    /// <summary>Copia los campos editables; false si el rubro no existe (no cambia nada).</summary>
    private async Task<bool> AplicarAsync(Empresa empresa, ActualizarEmpresaDto dto, CancellationToken ct)
    {
        var sector = await _db.CategoriasEmpleo.FindAsync([dto.SectorIndustrialId], ct);
        if (sector is null) return false;
        empresa.RazonSocial = dto.RazonSocial.Trim();
        empresa.SectorIndustrialId = sector.Id;
        empresa.SectorIndustrial = sector;
        empresa.TipoEmpresa = dto.TipoEmpresa;
        empresa.Beneficios = Limpiar(dto.Beneficios);
        empresa.ResenaEmpresa = Limpiar(dto.ResenaEmpresa);
        empresa.ModalidadContratacion = dto.ModalidadContratacion;
        if (dto.Telefono is not null) empresa.Usuario.Telefono = Limpiar(dto.Telefono);
        return true;
    }

    // ponytail: el logo se guarda junto a los comprobantes (mismo almacenamiento y directorio, nombre
    // aleatorio). Separar en otro contenedor si los logos pasan a servirse públicamente.
    public async Task<Resultado<EmpresaPerfilDto>> SubirLogoAsync(int usuarioId, IFormFile logo, CancellationToken ct = default)
    {
        var membresia = await MembresiaAsync(usuarioId, ct, rastrear: true);
        if (membresia is null) return Resultado<EmpresaPerfilDto>.NoEncontrado(MensajeSinEmpresa);
        if (membresia.Rol != RolesEmpresa.Administrador) return Resultado<EmpresaPerfilDto>.Prohibido(MensajeSoloAdministrador);

        if (logo.Length is 0 or > TamanoMaximoLogo)
            return Resultado<EmpresaPerfilDto>.Invalido("Logo", "El logo debe pesar como máximo 1 MB.");
        var tipo = await _almacenamiento.DetectarTipoAsync(logo, ct);
        if (tipo?.ContentType is not ("image/png" or "image/jpeg"))
            return Resultado<EmpresaPerfilDto>.Invalido("Logo", "El logo debe ser una imagen PNG o JPEG.");

        var empresa = membresia.Empresa;
        var anterior = empresa.LogoArchivo;
        empresa.LogoArchivo = await _almacenamiento.GuardarAsync(logo, tipo, ct);
        AgregarAuditoria(usuarioId, membresia.Rol, "Rectificacion", "LogoEmpresa", empresa.Id.ToString(), "GestionCuenta");
        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch
        {
            await _almacenamiento.EliminarAsync(empresa.LogoArchivo, CancellationToken.None);   // no dejar archivos sin dueño
            throw;
        }
        if (anterior is not null) await _almacenamiento.EliminarAsync(anterior, CancellationToken.None);

        return Resultado<EmpresaPerfilDto>.Ok(APerfil(membresia));
    }

    public async Task<Resultado<ArchivoDto>> AbrirLogoAsync(int usuarioId, CancellationToken ct = default)
    {
        var membresia = await MembresiaAsync(usuarioId, ct);
        if (membresia?.Empresa.LogoArchivo is not { } archivo)
            return Resultado<ArchivoDto>.NoEncontrado("La empresa no tiene logo.");
        var stream = await _almacenamiento.AbrirLecturaAsync(archivo, ct);
        if (stream is null)
        {
            _logger.LogError("Falta el logo de la empresa {EmpresaId} en el almacenamiento", membresia.EmpresaId);
            return Resultado<ArchivoDto>.NoEncontrado("La empresa no tiene logo.");
        }
        var tipoContenido = archivo.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
        return Resultado<ArchivoDto>.Ok(new ArchivoDto(stream, tipoContenido, archivo));
    }

    public async Task<Resultado<IReadOnlyList<MiembroEmpresaDto>>> ListarMiembrosAsync(int usuarioId, CancellationToken ct = default)
    {
        var membresia = await MembresiaAsync(usuarioId, ct);
        if (membresia is null) return Resultado<IReadOnlyList<MiembroEmpresaDto>>.NoEncontrado(MensajeSinEmpresa);
        // La lista trae correos de terceros: solo la ve quien administra el equipo (T-02).
        if (membresia.Rol != RolesEmpresa.Administrador)
            return Resultado<IReadOnlyList<MiembroEmpresaDto>>.Prohibido(MensajeSoloAdministrador);

        var miembros = await _db.UsuariosEmpresa.AsNoTracking()
            .Where(m => m.EmpresaId == membresia.EmpresaId)
            .OrderBy(m => m.Rol).ThenBy(m => m.Usuario.NombreCompleto)
            .Select(m => new MiembroEmpresaDto(m.UsuarioId, m.Usuario.NombreCompleto, m.Usuario.Email!, m.Rol, m.Usuario.Activo, m.FechaAlta))
            .ToListAsync(ct);
        foreach (var miembro in miembros)
            AgregarAuditoria(usuarioId, membresia.Rol, "ConsultaMiembro", "Usuario", miembro.UsuarioId.ToString(), "AdministracionEmpresa");
        if (miembros.Count > 0) await _db.SaveChangesAsync(ct);
        return Resultado<IReadOnlyList<MiembroEmpresaDto>>.Ok(miembros);
    }

    public async Task<Resultado<MiembroEmpresaDto>> AgregarReclutadorAsync(int usuarioId, NuevoReclutadorDto dto, CancellationToken ct = default)
    {
        if (!dto.AceptaTratamientoDatos)
            return Resultado<MiembroEmpresaDto>.Invalido(nameof(dto.AceptaTratamientoDatos),
                "El reclutador debe aceptar la autorización de tratamiento de datos antes de ser enrolado.");

        var membresia = await MembresiaAsync(usuarioId, ct);
        if (membresia is null) return Resultado<MiembroEmpresaDto>.NoEncontrado(MensajeSinEmpresa);
        if (membresia.Rol != RolesEmpresa.Administrador) return Resultado<MiembroEmpresaDto>.Prohibido(MensajeSoloAdministrador);

        // El reclutador hereda la comuna del administrador.
        var comunaId = await _db.Usuarios.Where(u => u.Id == usuarioId).Select(u => u.ComunaId).SingleAsync(ct);
        var alta = await PrepararMiembroAsync(membresia.Empresa, dto, RolesEmpresa.Reclutador, comunaId, "AltaReclutador", null, ct);
        if (!alta.Exito) return new(null, alta.Error, alta.Campo, alta.Mensaje);
        var nuevaMembresia = alta.Valor!;
        var reclutador = nuevaMembresia.Usuario;
        reclutador.PasswordHash = _hasher.HashPassword(reclutador, dto.Password);

        if (!await GuardarAsync(ct))
            return Resultado<MiembroEmpresaDto>.Conflicto(MensajeCuentaExistente);

        AgregarAuditoria(usuarioId, membresia.Rol, "AltaMiembro", "Usuario", reclutador.Id.ToString(), "AdministracionEmpresa");
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Usuario {AdminId} agregó al reclutador {UsuarioId} a la empresa {EmpresaId}",
            usuarioId, reclutador.Id, membresia.EmpresaId);
        return Resultado<MiembroEmpresaDto>.Ok(new MiembroEmpresaDto(
            reclutador.Id, reclutador.NombreCompleto, reclutador.Email!, nuevaMembresia.Rol, reclutador.Activo, nuevaMembresia.FechaAlta));
    }

    public async Task<Resultado<MiembroEmpresaDto>> DesactivarMiembroAsync(int usuarioId, int miembroId, CancellationToken ct = default)
    {
        var membresia = await MembresiaAsync(usuarioId, ct);
        if (membresia is null) return Resultado<MiembroEmpresaDto>.NoEncontrado(MensajeSinEmpresa);
        if (membresia.Rol != RolesEmpresa.Administrador) return Resultado<MiembroEmpresaDto>.Prohibido(MensajeSoloAdministrador);
        if (miembroId == usuarioId)
            return Resultado<MiembroEmpresaDto>.Prohibido("No puedes desactivar tu propia cuenta de administrador.");

        // Un usuario de otra empresa responde igual que uno inexistente.
        var objetivo = await _db.UsuariosEmpresa.Include(m => m.Usuario)
            .SingleOrDefaultAsync(m => m.UsuarioId == miembroId && m.EmpresaId == membresia.EmpresaId, ct);
        if (objetivo is null) return Resultado<MiembroEmpresaDto>.NoEncontrado("El usuario no pertenece a tu empresa.");
        // Quien desactiva es administrador activo y no puede ser el objetivo (ver arriba): siempre queda uno.

        objetivo.Usuario.Activo = false;
        AgregarAuditoria(usuarioId, membresia.Rol, "DesactivacionMiembro", "Usuario", miembroId.ToString(), "AdministracionEmpresa");
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Usuario {AdminId} desactivó al miembro {UsuarioId}", usuarioId, miembroId);

        return Resultado<MiembroEmpresaDto>.Ok(new MiembroEmpresaDto(
            objetivo.UsuarioId, objetivo.Usuario.NombreCompleto, objetivo.Usuario.Email!, objetivo.Rol, false, objetivo.FechaAlta));
    }

    public async Task<Resultado<MiembroEmpresaDto>> CambiarRolAsync(int usuarioId, int miembroId, string rol, CancellationToken ct = default)
    {
        var membresia = await MembresiaAsync(usuarioId, ct);
        if (membresia is null) return Resultado<MiembroEmpresaDto>.NoEncontrado(MensajeSinEmpresa);
        if (membresia.Rol != RolesEmpresa.Administrador) return Resultado<MiembroEmpresaDto>.Prohibido(MensajeSoloAdministrador);

        var objetivo = await _db.UsuariosEmpresa.Include(m => m.Usuario)
            .SingleOrDefaultAsync(m => m.UsuarioId == miembroId && m.EmpresaId == membresia.EmpresaId, ct);
        if (objetivo is null) return Resultado<MiembroEmpresaDto>.NoEncontrado("El usuario no pertenece a tu empresa.");
        if (!objetivo.Usuario.Activo)
            return Resultado<MiembroEmpresaDto>.Invalido("Rol", "No se puede cambiar el rol de un usuario desactivado.");

        // ponytail: revisar y guardar no es atómico; dos administradores que se degradan a la vez podrían
        // dejar la empresa sin administrador (hoy se repone en la BD). Usar transacción serializable si llega a pasar.
        if (objetivo.Rol == RolesEmpresa.Administrador && rol != RolesEmpresa.Administrador
            && !await _db.UsuariosEmpresa.AnyAsync(m => m.EmpresaId == membresia.EmpresaId && m.UsuarioId != miembroId
                && m.Rol == RolesEmpresa.Administrador && m.Usuario.Activo, ct))
            return Resultado<MiembroEmpresaDto>.Invalido("Rol", "La empresa debe conservar al menos un administrador activo.");

        if (objetivo.Rol != rol)
        {
            objetivo.Rol = rol;
            AgregarAuditoria(usuarioId, membresia.Rol, "CambioRol", "Usuario", miembroId.ToString(), "AdministracionEmpresa");
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("Usuario {AdminId} cambió el rol de {UsuarioId} a {Rol}", usuarioId, miembroId, rol);
        }
        return Resultado<MiembroEmpresaDto>.Ok(new MiembroEmpresaDto(
            objetivo.UsuarioId, objetivo.Usuario.NombreCompleto, objetivo.Usuario.Email!, objetivo.Rol, true, objetivo.FechaAlta));
    }

    /// <summary>Membresía del usuario si está activo; incluye empresa y rubro.</summary>
    private Task<UsuarioEmpresa?> MembresiaAsync(int usuarioId, CancellationToken ct, bool rastrear = false)
    {
        var consulta = _db.UsuariosEmpresa
            .Include(m => m.Empresa).ThenInclude(e => e.SectorIndustrial)
            .Include(m => m.Empresa).ThenInclude(e => e.Usuario)
            .Where(m => m.UsuarioId == usuarioId && m.Usuario.Activo);
        return (rastrear ? consulta : consulta.AsNoTracking()).SingleOrDefaultAsync(ct);
    }

    /// <summary>Guarda; devuelve false si un RUN, correo o RUT duplicado entró en paralelo.</summary>
    private async Task<bool> GuardarAsync(CancellationToken ct)
    {
        try
        {
            await _db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2627 or 2601 })
        {
            return false;
        }
    }

    private static string? Limpiar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private void AgregarAuditoria(int actorId, string rol, string accion, string recurso, string? recursoId, string finalidad) =>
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

    private static EmpresaPerfilDto APerfil(UsuarioEmpresa m) => new(
        m.Empresa.Id, m.Empresa.RutEmpresa, m.Empresa.RazonSocial, m.Empresa.SectorIndustrialId,
        m.Empresa.SectorIndustrial.Nombre, m.Empresa.TipoEmpresa, m.Empresa.Beneficios,
        m.Empresa.DominioCorreo, m.Empresa.EstadoValidacion, m.Rol,
        m.Empresa.ResenaEmpresa, m.Empresa.ModalidadContratacion, m.Empresa.LogoArchivo is not null,
        // Es un dato del representante: como los correos del equipo (T-02), el reclutador no lo recibe.
        m.Rol == RolesEmpresa.Administrador ? m.Empresa.Usuario.Telefono : null);
}
