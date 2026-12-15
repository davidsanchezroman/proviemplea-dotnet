using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IEmpresaService
{
    Task<Resultado<RegistroEmpresaRespuestaDto>> RegistrarAsync(RegistroEmpresaDto dto, CancellationToken ct = default);

    /// <summary>Alta presencial (T-07): empresa aprobada con su primer administrador y clave temporal.</summary>
    Task<Resultado<AccesoEntregadoDto>> CrearPorOmilAsync(int adminId, AltaEmpresaOmilDto dto, CancellationToken ct = default);

    /// <summary>Alta presencial (T-07): suma un administrador o reclutador a una empresa aprobada, con clave temporal.</summary>
    Task<Resultado<AccesoEntregadoDto>> CrearUsuarioPorOmilAsync(int adminId, int empresaId, AltaUsuarioEmpresaOmilDto dto, CancellationToken ct = default);

    /// <summary>La OMIL entrega otra clave temporal a un usuario de la empresa que aún no crea la suya.</summary>
    Task<Resultado<AccesoEntregadoDto>> EntregarAccesoAsync(int adminId, int empresaId, int usuarioId, CancellationToken ct = default);

    /// <summary>Empresa del usuario autenticado (cualquier rol).</summary>
    Task<Resultado<EmpresaPerfilDto>> ObtenerAsync(int usuarioId, CancellationToken ct = default);

    /// <summary>Solo Administrador.</summary>
    Task<Resultado<EmpresaPerfilDto>> ActualizarAsync(int usuarioId, ActualizarEmpresaDto dto, CancellationToken ct = default);

    /// <summary>La OMIL corrige el perfil de una empresa (T-06); mismos campos que su administrador.</summary>
    Task<Resultado<bool>> RectificarPorOmilAsync(int adminId, int empresaId, ActualizarEmpresaDto dto, CancellationToken ct = default);

    /// <summary>Reemplaza el logo (solo Administrador; PNG o JPEG verificado por firma, máximo 1 MB).</summary>
    Task<Resultado<EmpresaPerfilDto>> SubirLogoAsync(int usuarioId, IFormFile logo, CancellationToken ct = default);

    /// <summary>Logo de la empresa del usuario, o NoEncontrado si no tiene.</summary>
    Task<Resultado<ArchivoDto>> AbrirLogoAsync(int usuarioId, CancellationToken ct = default);

    /// <summary>Usuarios de la empresa del usuario autenticado. Solo Administrador (incluye correos).</summary>
    Task<Resultado<IReadOnlyList<MiembroEmpresaDto>>> ListarMiembrosAsync(int usuarioId, CancellationToken ct = default);

    /// <summary>Solo Administrador. El correo debe ser del dominio de la empresa.</summary>
    Task<Resultado<MiembroEmpresaDto>> AgregarReclutadorAsync(int usuarioId, NuevoReclutadorDto dto, CancellationToken ct = default);

    /// <summary>Solo Administrador. Desactiva (no borra) a otro miembro de su empresa.</summary>
    Task<Resultado<MiembroEmpresaDto>> DesactivarMiembroAsync(int usuarioId, int miembroId, CancellationToken ct = default);

    /// <summary>Solo Administrador. Cambia el rol de un miembro activo sin dejar la empresa sin administrador activo.</summary>
    Task<Resultado<MiembroEmpresaDto>> CambiarRolAsync(int usuarioId, int miembroId, string rol, CancellationToken ct = default);
}
