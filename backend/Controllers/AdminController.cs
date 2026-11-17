using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

/// <summary>Panel de control OMIL: revisión de comprobantes y aprobación de cuentas (PB_13, RF_06).</summary>
[ApiController]
[Route("api/admin")]
[Authorize(Roles = Roles.AdminOmil)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminController : ControllerBase
{
    private readonly IAdminService _admin;

    public AdminController(IAdminService admin)
    {
        _admin = admin;
    }

    /// <summary>Vecinos por estado de validación (por defecto, Pendiente), del más antiguo al más reciente.</summary>
    [HttpGet("vecinos")]
    [ProducesResponseType(typeof(PaginaDto<VecinoAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginaDto<VecinoAdminDto>>> ListarVecinos(
        [FromQuery, AllowedValues("Pendiente", "Aprobada", "Rechazada")] string estado = "Pendiente",
        [FromQuery, Range(1, int.MaxValue)] int pagina = 1,
        [FromQuery, Range(1, 50)] int tamanoPagina = 20,
        CancellationToken ct = default) =>
        Ok(await _admin.ListarVecinosAsync(estado, pagina, tamanoPagina, ct));

    /// <summary>Detalle del vecino con sus comprobantes y el historial de validaciones.</summary>
    [HttpGet("vecinos/{id:int}")]
    [ProducesResponseType(typeof(VecinoDetalleAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ObtenerVecino(int id, CancellationToken ct) =>
        this.Responder(await _admin.ObtenerVecinoAsync(id, ct), Ok);

    /// <summary>Aprueba o rechaza la cuenta de un vecino. Al aprobarla, su perfil aparece en la vitrina.</summary>
    [HttpPatch("vecinos/{id:int}/estado")]
    [ProducesResponseType(typeof(VecinoAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> CambiarEstadoVecino(int id, [FromBody] CambiarEstadoDto dto, CancellationToken ct) =>
        this.Responder(await _admin.CambiarEstadoVecinoAsync(User.Id(), id, dto, ct), Ok);

    /// <summary>Empresas por estado de validación (por defecto, Pendiente).</summary>
    [HttpGet("empresas")]
    [ProducesResponseType(typeof(PaginaDto<EmpresaAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginaDto<EmpresaAdminDto>>> ListarEmpresas(
        [FromQuery, AllowedValues("Pendiente", "Aprobada", "Rechazada")] string estado = "Pendiente",
        [FromQuery, Range(1, int.MaxValue)] int pagina = 1,
        [FromQuery, Range(1, 50)] int tamanoPagina = 20,
        CancellationToken ct = default) =>
        Ok(await _admin.ListarEmpresasAsync(estado, pagina, tamanoPagina, ct));

    /// <summary>Detalle de la empresa con sus usuarios y el historial de validaciones.</summary>
    [HttpGet("empresas/{id:int}")]
    [ProducesResponseType(typeof(EmpresaDetalleAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ObtenerEmpresa(int id, CancellationToken ct) =>
        this.Responder(await _admin.ObtenerEmpresaAsync(id, ct), Ok);

    /// <summary>Aprueba o rechaza una empresa y a todos sus usuarios. Al aprobarla, puede buscar en la vitrina.</summary>
    [HttpPatch("empresas/{id:int}/estado")]
    [ProducesResponseType(typeof(EmpresaAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> CambiarEstadoEmpresa(int id, [FromBody] CambiarEstadoDto dto, CancellationToken ct) =>
        this.Responder(await _admin.CambiarEstadoEmpresaAsync(User.Id(), id, dto, ct), Ok);

    /// <summary>Muestra el comprobante de residencia (PDF o imagen) en el navegador.</summary>
    [HttpGet("comprobantes/{id:int}/archivo")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK, "application/pdf", "image/png", "image/jpeg")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> VerComprobante(int id, CancellationToken ct) =>
        this.Responder(await _admin.AbrirComprobanteAsync(id, ct), archivo =>
        {
            // inline: se abre en el visor del navegador. nosniff: el navegador respeta el tipo validado.
            Response.Headers.ContentDisposition = $"inline; filename=\"comprobante-{id}{Path.GetExtension(archivo.NombreDescarga)}\"";
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(archivo.Contenido, archivo.TipoContenido);
        });
}
