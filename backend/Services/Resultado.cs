namespace ProviEmplea.Services;

public enum TipoError
{
    /// <summary>400: dato inválido en un campo concreto.</summary>
    Validacion,
    /// <summary>409: el recurso ya existe.</summary>
    Conflicto,
    /// <summary>403: autenticado pero sin permiso para la acción.</summary>
    Prohibido,
    /// <summary>404: no existe o no pertenece al usuario (no se distingue a propósito).</summary>
    NoEncontrado
}

/// <summary>Resultado de una operación de servicio, sin excepciones para errores esperados.</summary>
public record Resultado<T>(T? Valor, TipoError? Error, string? Campo, string? Mensaje)
{
    public bool Exito => Error is null;

    public static Resultado<T> Ok(T valor) => new(valor, null, null, null);
    public static Resultado<T> Invalido(string campo, string mensaje) => new(default, TipoError.Validacion, campo, mensaje);
    public static Resultado<T> Conflicto(string mensaje) => new(default, TipoError.Conflicto, null, mensaje);
    public static Resultado<T> Prohibido(string mensaje) => new(default, TipoError.Prohibido, null, mensaje);
    public static Resultado<T> NoEncontrado(string mensaje) => new(default, TipoError.NoEncontrado, null, mensaje);
}
