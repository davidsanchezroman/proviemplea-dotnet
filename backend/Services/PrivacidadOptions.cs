namespace ProviEmplea.Services;

public sealed class PrivacidadOptions
{
    public const string Seccion = "Privacidad";

    public bool EsProvisional { get; set; } = true;
    public string Version { get; set; } = "MUESTRA-2026-01";
    public string UrlPolitica { get; set; } = "https://example.invalid/politica-privacidad-provisoria";
    public string TextoConsentimientoDatos { get; set; } =
        "MUESTRA PROVISORIA, NO APROBADA. Autorizo el tratamiento de mis datos personales para crear y administrar mi cuenta ProviEmplea y hacer posible la intermediacion laboral municipal. Si soy postulante, incluye publicar mi perfil en la vitrina de curriculum ciego y derivarlo a procesos de seleccion; si represento a una empresa, incluye validar la empresa, administrar sus usuarios y habilitar busquedas de candidatos. El texto y la politica definitivos deben ser provistos por la OMIL y revisados por el area juridica municipal antes de produccion.";
    public string TextoConsentimientoInclusion { get; set; } =
        "MUESTRA PROVISORIA, NO APROBADA. Autorizo de forma separada y opcional el tratamiento de mi indicador de inclusion laboral, exclusivamente para facilitar mi participacion en procesos de seleccion e inclusion. No aceptar esta autorizacion no impide usar el servicio general. El texto definitivo debe ser provisto por la OMIL y revisado por el area juridica municipal.";
    public string TextoConsentimientoContacto { get; set; } =
        "MUESTRA PROVISORIA, NO APROBADA. Autorizo de forma separada y opcional que la OMIL entregue mi nombre, correo y telefono a las empresas a las que derive mi perfil, para que puedan contactarme y continuar el proceso de seleccion. Recibire un aviso cada vez que se entreguen. Puedo retirar esta autorizacion cuando quiera: la empresa dejara de ver mis datos en la plataforma, aunque podria haberlos copiado antes. No aceptar no impide usar el servicio ni que la OMIL me derive. El texto definitivo debe ser provisto por la OMIL y revisado por el area juridica municipal.";
    public int DiasInactividadMuestra { get; set; } = 365;
    public bool RetencionAutomaticaHabilitada { get; set; }

    public bool TienePoliticaDefinitiva =>
        !EsProvisional
        && !Version.StartsWith("MUESTRA", StringComparison.OrdinalIgnoreCase)
        && Uri.TryCreate(UrlPolitica, UriKind.Absolute, out var uri)
        && uri.Host != "example.invalid"
        && !TextoConsentimientoDatos.Contains("MUESTRA", StringComparison.OrdinalIgnoreCase)
        && !TextoConsentimientoInclusion.Contains("MUESTRA", StringComparison.OrdinalIgnoreCase)
        && !TextoConsentimientoContacto.Contains("MUESTRA", StringComparison.OrdinalIgnoreCase);
}
