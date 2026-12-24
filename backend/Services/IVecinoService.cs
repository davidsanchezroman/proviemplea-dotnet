using ProviEmplea.DTOs;

namespace ProviEmplea.Services;

public interface IVecinoService
{
    Task<ResultadoRegistro> RegistrarAsync(RegistroVecinoDto dto, CancellationToken ct = default);
    Task<ResultadoRegistro> SubirComprobanteTrasRechazoAsync(NuevoComprobanteDto dto, CancellationToken ct = default);

    /// <summary>Alta presencial (T-07): cuenta aprobada, con el ejecutivo como autor y clave temporal si hay correo.</summary>
    Task<Resultado<AccesoEntregadoDto>> CrearPorOmilAsync(int adminId, AltaVecinoOmilDto dto, CancellationToken ct = default);

    /// <summary>Entrega una clave temporal a un vecino que aún no tiene una clave propia.</summary>
    Task<Resultado<AccesoEntregadoDto>> EntregarAccesoAsync(int adminId, int vecinoId, CancellationToken ct = default);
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
