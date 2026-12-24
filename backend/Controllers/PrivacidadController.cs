using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

[ApiController]
[Route("api/privacidad")]
public sealed class PrivacidadController : ControllerBase
{
    private readonly PrivacidadOptions _opciones;

    public PrivacidadController(IOptions<PrivacidadOptions> opciones) => _opciones = opciones.Value;

    /// <summary>Expone el aviso y los consentimientos configurados; indica expresamente si son provisionales.</summary>
    [HttpGet("consentimientos")]
    [ProducesResponseType(typeof(PoliticaPrivacidadDto), StatusCodes.Status200OK)]
    public ActionResult<PoliticaPrivacidadDto> ObtenerConsentimientos() =>
        Ok(new PoliticaPrivacidadDto(
            _opciones.EsProvisional,
            _opciones.Version,
            _opciones.UrlPolitica,
            _opciones.TextoConsentimientoDatos,
            _opciones.TextoConsentimientoInclusion,
            _opciones.TextoConsentimientoContacto,
            _opciones.DiasInactividadMuestra,
            _opciones.RetencionAutomaticaHabilitada));
}
