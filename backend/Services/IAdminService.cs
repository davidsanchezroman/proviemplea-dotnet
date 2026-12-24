using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

/// <summary>Panel OMIL: revisión y validación de cuentas (PB_13, RF_06).</summary>
public interface IAdminService
{
    Task<PaginaDto<VecinoAdminDto>> ListarVecinosAsync(int adminId, string estado, int pagina, int tamanoPagina, CancellationToken ct = default);
    Task<Resultado<VecinoDetalleAdminDto>> ObtenerVecinoAsync(int adminId, int vecinoId, CancellationToken ct = default);
    Task<Resultado<VecinoAdminDto>> CambiarEstadoVecinoAsync(int adminId, int vecinoId, CambiarEstadoDto dto, CancellationToken ct = default);

    Task<PaginaDto<EmpresaAdminDto>> ListarEmpresasAsync(int adminId, string estado, int pagina, int tamanoPagina, CancellationToken ct = default);
    Task<Resultado<EmpresaDetalleAdminDto>> ObtenerEmpresaAsync(int adminId, int empresaId, CancellationToken ct = default);
    Task<Resultado<EmpresaAdminDto>> CambiarEstadoEmpresaAsync(int adminId, int empresaId, CambiarEstadoDto dto, CancellationToken ct = default);

    /// <summary>Archivo del comprobante para que la OMIL lo revise.</summary>
    Task<Resultado<ArchivoDto>> AbrirComprobanteAsync(int adminId, int comprobanteId, CancellationToken ct = default);
}

public sealed record ArchivoDto(Stream Contenido, string TipoContenido, string NombreDescarga);
