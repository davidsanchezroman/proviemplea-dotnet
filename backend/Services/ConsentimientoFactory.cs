using ProviEmplea.Models;

namespace ProviEmplea.Services;

internal static class ConsentimientoFactory
{
    public static Consentimiento Crear(
        Usuario usuario,
        string tipo,
        bool aceptado,
        string origen,
        PrivacidadOptions opciones,
        DateTimeOffset fechaUtc,
        string? respaldo = null) => new()
    {
        Usuario = usuario,
        Tipo = tipo,
        Aceptado = aceptado,
        VersionDocumento = opciones.Version,
        UrlDocumento = opciones.UrlPolitica,
        TextoConsentimiento = tipo switch
        {
            TiposConsentimiento.DatosPersonales => opciones.TextoConsentimientoDatos,
            TiposConsentimiento.InclusionLaboral => opciones.TextoConsentimientoInclusion,
            TiposConsentimiento.ContactoEmpresas => opciones.TextoConsentimientoContacto,
            _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de consentimiento desconocido."),
        },
        FechaUtc = fechaUtc.UtcDateTime,
        Origen = origen,
        Respaldo = respaldo,
    };
}
