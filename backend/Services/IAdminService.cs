using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

/// <summary>Panel OMIL: revisión y validación de cuentas (PB_13, RF_06).</summary>
public interface IAdminService
{
    Task<PaginaDto<VecinoAdminDto>> ListarVecinosAsync(string estado, int pagina, int tamanoPagina, CancellationToken ct = default);
    Task<Resultado<VecinoDetalleAdminDto>> ObtenerVecinoAsync(int vecinoId, CancellationToken ct = default);
    Task<Resultado<VecinoAdminDto>> CambiarEstadoVecinoAsync(int adminId, int vecinoId, CambiarEstadoDto dto, CancellationToken ct = default);

    Task<PaginaDto<EmpresaAdminDto>> ListarEmpresasAsync(string estado, int pagina, int tamanoPagina, CancellationToken ct = default);
    Task<Resultado<EmpresaDetalleAdminDto>> ObtenerEmpresaAsync(int empresaId, CancellationToken ct = default);
    Task<Resultado<EmpresaAdminDto>> CambiarEstadoEmpresaAsync(int adminId, int empresaId, CambiarEstadoDto dto, CancellationToken ct = default);

    /// <summary>Archivo del comprobante para que la OMIL lo revise.</summary>
    Task<Resultado<ArchivoDto>> AbrirComprobanteAsync(int comprobanteId, CancellationToken ct = default);
}

public sealed record ArchivoDto(Stream Contenido, string TipoContenido, string NombreDescarga);
