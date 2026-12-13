namespace ProviEmplea.Auth;

/// <summary>
/// Acciones que puede usar una cuenta con clave temporal (T-07). Las demás responden 403 hasta que
/// la persona la cambie: la clave la conoció el ejecutivo que creó la cuenta.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PermiteClaveTemporalAttribute : Attribute;
