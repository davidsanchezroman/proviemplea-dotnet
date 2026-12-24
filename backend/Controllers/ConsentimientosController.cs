using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

[ApiController]
[Route("api/consentimientos/me")]
[Authorize]
public sealed class ConsentimientosController : ControllerBase
{
    private readonly IConsentimientoService _consentimientos;

    public ConsentimientosController(IConsentimientoService consentimientos) => _consentimientos = consentimientos;

    /// <summary>Consulta el estado vigente de los consentimientos propios.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<EstadoConsentimientoDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EstadoConsentimientoDto>>> Obtener(CancellationToken ct) =>
        Ok(await _consentimientos.ObtenerAsync(User.Id(), RolActual(), ct));

    /// <summary>Consulta el historial propio de decisiones y las versiones exactas de los textos aceptados.</summary>
    [HttpGet("historial")]
    [ProducesResponseType(typeof(IReadOnlyList<ConsentimientoHistorialDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ConsentimientoHistorialDto>>> Historial(CancellationToken ct) =>
        Ok(await _consentimientos.HistorialAsync(User.Id(), RolActual(), ct));

    /// <summary>Registra una nueva decisión general; revocarla oculta el perfil y bloquea nuevas búsquedas.</summary>
    [HttpPut("datos-personales")]
    [ProducesResponseType(typeof(EstadoConsentimientoDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> ActualizarDatosPersonales(
        [FromBody] CambiarConsentimientoDto dto, CancellationToken ct) =>
        Responder(await _consentimientos.ActualizarAsync(
            User.Id(), RolActual(), TiposConsentimiento.DatosPersonales, dto.Acepta, ct));

    /// <summary>Registra por separado la decisión opcional sobre el indicador de inclusión laboral.</summary>
    [HttpPut("inclusion-laboral")]
    [ProducesResponseType(typeof(EstadoConsentimientoDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> ActualizarInclusion(
        [FromBody] CambiarConsentimientoDto dto, CancellationToken ct) =>
        Responder(await _consentimientos.ActualizarAsync(
            User.Id(), RolActual(), TiposConsentimiento.InclusionLaboral, dto.Acepta, ct));

    /// <summary>Registra la decisión opcional de entregar el contacto a las empresas a las que derive la OMIL.</summary>
    /// <remarks>Al revocarla, las empresas dejan de ver de inmediato los datos ya compartidos.</remarks>
    [HttpPut("contacto-empresas")]
    [Authorize(Roles = Roles.Vecino)]
    [ProducesResponseType(typeof(EstadoConsentimientoDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> ActualizarContacto(
        [FromBody] CambiarConsentimientoDto dto, CancellationToken ct) =>
        Responder(await _consentimientos.ActualizarAsync(
            User.Id(), RolActual(), TiposConsentimiento.ContactoEmpresas, dto.Acepta, ct));

    private string RolActual() =>
        User.FindFirst(TokenService.ClaimRol)?.Value ?? "Desconocido";

    private ActionResult Responder(Resultado<EstadoConsentimientoDto> resultado)
    {
        if (resultado.Exito) return Ok(resultado.Valor);
        return resultado.Error switch
        {
            TipoError.NoEncontrado => Problem(resultado.Mensaje, statusCode: StatusCodes.Status404NotFound),
            _ => Problem(resultado.Mensaje, statusCode: StatusCodes.Status400BadRequest),
        };
    }
}
