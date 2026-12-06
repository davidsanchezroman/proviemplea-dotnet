using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IVecinoService
{
    Task<ResultadoRegistro> RegistrarAsync(RegistroVecinoDto dto, CancellationToken ct = default);
    Task<ResultadoRegistro> SubirComprobanteTrasRechazoAsync(NuevoComprobanteDto dto, CancellationToken ct = default);
}

public enum ErrorRegistro
{
    ComunaInexistente,
    ArchivoInvalido,
    CuentaExistente,
    ConsentimientoRequerido,
    CredencialesInvalidas,
    CuentaNoRechazada
}

public record ResultadoRegistro(RegistroVecinoRespuestaDto? Vecino, ErrorRegistro? Error, string? Mensaje)
{
    public static ResultadoRegistro Ok(RegistroVecinoRespuestaDto vecino) => new(vecino, null, null);
    public static ResultadoRegistro Falla(ErrorRegistro error, string mensaje) => new(null, error, mensaje);
}
