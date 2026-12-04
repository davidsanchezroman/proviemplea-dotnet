using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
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
    private readonly ISolicitudAnonimizacionService _anonimizacion;
    private readonly ISolicitudTalentoService _solicitudesTalento;
    private readonly IEstadisticasService _estadisticas;

    public AdminController(
        IAdminService admin,
        ISolicitudAnonimizacionService anonimizacion,
        ISolicitudTalentoService solicitudesTalento,
        IEstadisticasService estadisticas)
    {
        _admin = admin;
        _anonimizacion = anonimizacion;
        _solicitudesTalento = solicitudesTalento;
        _estadisticas = estadisticas;
    }

    /// <summary>
    /// Métricas de empleabilidad (RF_08): talentos en vitrina, solicitudes por etapa, contratados,
    /// tasa de contratación y días promedio hasta la contratación. Solo cifras agregadas; la de
    /// contratados por la Ley 21.015 se oculta (null) cuando está entre 1 y 4.
    /// </summary>
    [HttpGet("estadisticas")]
    [ProducesResponseType(typeof(EstadisticasEmpleabilidadDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<EstadisticasEmpleabilidadDto>> ObtenerEstadisticas(CancellationToken ct) =>
        Ok(await _estadisticas.ObtenerAsync(ct));

    /// <summary>Vecinos por estado de validación (por defecto, Pendiente), del más antiguo al más reciente.</summary>
    [HttpGet("vecinos")]
    [ProducesResponseType(typeof(PaginaDto<VecinoAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginaDto<VecinoAdminDto>>> ListarVecinos(
        [FromQuery, AllowedValues("Pendiente", "Aprobada", "Rechazada")] string estado = "Pendiente",
        [FromQuery, Range(1, int.MaxValue)] int pagina = 1,
        [FromQuery, Range(1, 50)] int tamanoPagina = 20,
        CancellationToken ct = default) =>
        Ok(await _admin.ListarVecinosAsync(User.Id(), estado, pagina, tamanoPagina, ct));

    /// <summary>Detalle del vecino con sus comprobantes y el historial de validaciones.</summary>
    [HttpGet("vecinos/{id:int}")]
    [ProducesResponseType(typeof(VecinoDetalleAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ObtenerVecino(int id, CancellationToken ct) =>
        this.Responder(await _admin.ObtenerVecinoAsync(User.Id(), id, ct), Ok);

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
        Ok(await _admin.ListarEmpresasAsync(User.Id(), estado, pagina, tamanoPagina, ct));

    /// <summary>Detalle de la empresa con sus usuarios y el historial de validaciones.</summary>
    [HttpGet("empresas/{id:int}")]
    [ProducesResponseType(typeof(EmpresaDetalleAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ObtenerEmpresa(int id, CancellationToken ct) =>
        this.Responder(await _admin.ObtenerEmpresaAsync(User.Id(), id, ct), Ok);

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
        this.Responder(await _admin.AbrirComprobanteAsync(User.Id(), id, ct), archivo =>
        {
            // inline: se abre en el visor del navegador. nosniff: el navegador respeta el tipo validado.
            Response.Headers.ContentDisposition = $"inline; filename=\"comprobante-{id}{Path.GetExtension(archivo.NombreDescarga)}\"";
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(archivo.Contenido, archivo.TipoContenido);
        });

    /// <summary>Lista solicitudes de anonimización sin exponer los datos personales del titular.</summary>
    [HttpGet("anonimizaciones")]
    [ProducesResponseType(typeof(IReadOnlyList<SolicitudAnonimizacionAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult> ListarAnonimizaciones(CancellationToken ct) =>
        Ok(await _anonimizacion.ListarPendientesAsync(User.Id(), ct));

    /// <summary>Resuelve una solicitud; la anonimización se bloquea mientras existan postulaciones activas.</summary>
    [HttpPatch("anonimizaciones/{id:int}")]
    [ProducesResponseType(typeof(SolicitudAnonimizacionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> ResolverAnonimizacion(
        int id, [FromBody] ResolverAnonimizacionDto dto, CancellationToken ct)
    {
        var resultado = await _anonimizacion.ResolverAsync(User.Id(), id, dto, ct);
        if (resultado.Exito) return Ok(resultado.Valor);
        return resultado.Error == TipoError.Conflicto
            ? Problem(resultado.Mensaje, statusCode: StatusCodes.Status409Conflict)
            : Problem(resultado.Mensaje, statusCode: StatusCodes.Status404NotFound);
    }

    /// <summary>
    /// Seguimiento de solicitudes de talento (RF_08), por estado y de la más antigua a la más
    /// reciente. Sin datos personales: el talento se identifica por su código.
    /// </summary>
    [HttpGet("solicitudes-talento")]
    [ProducesResponseType(typeof(PaginaDto<SolicitudTalentoAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginaDto<SolicitudTalentoAdminDto>>> ListarSolicitudesTalento(
        [FromQuery, AllowedValues(null, EstadosSolicitudTalento.PendienteOmil, EstadosSolicitudTalento.Autorizada,
            EstadosSolicitudTalento.Entrevista, EstadosSolicitudTalento.Contratado,
            EstadosSolicitudTalento.NoSeleccionado, EstadosSolicitudTalento.Cerrada)] string? estado = null,
        [FromQuery, Range(1, int.MaxValue)] int pagina = 1,
        [FromQuery, Range(1, 50)] int tamanoPagina = 20,
        CancellationToken ct = default) =>
        Ok(await _solicitudesTalento.ListarAsync(estado, pagina, tamanoPagina, ct: ct));

    /// <summary>Detalle de una solicitud de talento con su historial de etapas.</summary>
    [HttpGet("solicitudes-talento/{id:int}")]
    [ProducesResponseType(typeof(SolicitudTalentoDetalleAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ObtenerSolicitudTalento(int id, CancellationToken ct) =>
        this.Responder(await _solicitudesTalento.ObtenerAsync(id, ct), Ok);

    /// <summary>Autoriza a la empresa solicitante a recibir el CV ciego mediante la intermediación OMIL.</summary>
    [HttpPatch("solicitudes-talento/{id:int}/autorizar")]
    [ProducesResponseType(typeof(SolicitudTalentoAutorizadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> AutorizarSolicitudTalento(int id, CancellationToken ct) =>
        this.Responder(await _solicitudesTalento.AutorizarAsync(User.Id(), id, ct), Ok);

    /// <summary>
    /// Registra la etapa del proceso de selección (Entrevista, Contratado, No seleccionado o
    /// Cerrada). Al contratar, el talento sale de la vitrina y se cierran sus otras solicitudes.
    /// </summary>
    [HttpPatch("solicitudes-talento/{id:int}/etapa")]
    [ProducesResponseType(typeof(SolicitudTalentoEtapaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> CambiarEtapaSolicitudTalento(
        int id, [FromBody] CambiarEtapaSolicitudDto dto, CancellationToken ct) =>
        this.Responder(await _solicitudesTalento.CambiarEtapaAsync(User.Id(), id, dto, ct), Ok);
}
