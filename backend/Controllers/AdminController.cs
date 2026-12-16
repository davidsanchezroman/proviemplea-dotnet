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
    private readonly IDatosTitularService _datosTitular;
    private readonly IEmpresaService _empresas;
    private readonly IVecinoService _vecinos;
    private readonly IConsentimientoService _consentimientos;

    public AdminController(
        IAdminService admin,
        ISolicitudAnonimizacionService anonimizacion,
        ISolicitudTalentoService solicitudesTalento,
        IEstadisticasService estadisticas,
        IDatosTitularService datosTitular,
        IEmpresaService empresas,
        IVecinoService vecinos,
        IConsentimientoService consentimientos)
    {
        _consentimientos = consentimientos;
        _vecinos = vecinos;
        _datosTitular = datosTitular;
        _empresas = empresas;
        _admin = admin;
        _anonimizacion = anonimizacion;
        _solicitudesTalento = solicitudesTalento;
        _estadisticas = estadisticas;
    }

    /// <summary>
    /// Métricas de empleabilidad (RF_08): talentos en vitrina, solicitudes por etapa, contratados,
    /// tasa de contratación y días promedio hasta la contratación. Solo cifras agregadas; la de
    /// contratados por la Ley 21.015 se oculta (null) cuando está entre 1 y 4. Con desde/hasta, las
    /// cifras de solicitudes se acotan a las creadas en ese rango; también trae carreras y
    /// competencias más solicitadas y días promedio a la primera gestión OMIL (T-09).
    /// </summary>
    /// <param name="desde">Opcional: primer día (UTC) de las solicitudes a contar.</param>
    /// <param name="hasta">Opcional: último día (UTC), incluido.</param>
    /// <param name="ct">Cancelación.</param>
    [HttpGet("estadisticas")]
    [ProducesResponseType(typeof(EstadisticasEmpleabilidadDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EstadisticasEmpleabilidadDto>> ObtenerEstadisticas(
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, CancellationToken ct)
    {
        if (desde > hasta) return RangoInvalido();
        return Ok(await _estadisticas.ObtenerAsync(desde, hasta, ct));
    }

    /// <summary>
    /// Reporte Excel de gestión (T-10): hojas Resumen, Solicitudes, Empresas y Talentos, sin datos
    /// personales de vecinos (talentos por código TAL). Cada descarga queda en AuditoriaAccesoDatos.
    /// </summary>
    /// <param name="desde">Opcional: primer día (UTC) de las solicitudes a incluir.</param>
    /// <param name="hasta">Opcional: último día (UTC), incluido.</param>
    /// <param name="ct">Cancelación.</param>
    [HttpGet("reportes/excel")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, TipoExcel)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult> DescargarReporteExcel(
        [FromQuery] DateOnly? desde, [FromQuery] DateOnly? hasta, CancellationToken ct)
    {
        if (desde > hasta) return RangoInvalido();
        var libro = await _estadisticas.GenerarExcelAsync(User.Id(), desde, hasta, ct);
        Response.Headers.CacheControl = "no-store";   // reporte de gestión: sin copia en caché ni proxy
        return File(libro, TipoExcel, "proviemplea-reporte.xlsx");
    }

    private const string TipoExcel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private ActionResult RangoInvalido()
    {
        ModelState.AddModelError("desde", "La fecha inicial no puede ser posterior a la final.");
        return ValidationProblem(ModelState);
    }

    /// <summary>Vecinos por estado de validación (por defecto, Pendiente), del más antiguo al más reciente.</summary>
    [HttpGet("vecinos")]
    [ProducesResponseType(typeof(PaginaDto<VecinoAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginaDto<VecinoAdminDto>>> ListarVecinos(
        [FromQuery, AllowedValues("Pendiente", "Aprobada", "Rechazada", "Todos", ErrorMessage = "Estado no válido. Use: Pendiente, Aprobada, Rechazada o Todos.")] string estado = "Pendiente",
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La página debe ser 1 o mayor.")] int pagina = 1,
        [FromQuery, Range(1, 50, ErrorMessage = "El tamaño de página debe estar entre 1 y 50.")] int tamanoPagina = 20,
        CancellationToken ct = default) =>
        Ok(await _admin.ListarVecinosAsync(User.Id(), estado, pagina, tamanoPagina, ct));

    /// <summary>Detalle del vecino con sus comprobantes y el historial de validaciones.</summary>
    [HttpGet("vecinos/{id:int}")]
    [ProducesResponseType(typeof(VecinoDetalleAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ObtenerVecino(int id, CancellationToken ct) =>
        this.Responder(await _admin.ObtenerVecinoAsync(User.Id(), id, ct), Ok);

    /// <summary>
    /// Alta presencial de un talento (T-07). La cuenta queda aprobada y con el ejecutivo como autor. Si
    /// trae correo, la respuesta incluye una clave temporal que no se vuelve a mostrar.
    /// </summary>
    /// <response code="409">El RUN o el correo ya tiene cuenta.</response>
    [HttpPost("vecinos")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(VecinosController.LimiteFormulario)]
    [RequestFormLimits(MultipartBodyLengthLimit = VecinosController.LimiteFormulario)]
    [ProducesResponseType(typeof(AccesoEntregadoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> CrearVecino([FromForm] AltaVecinoOmilDto dto, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";   // lleva la clave temporal
        return this.Responder(await _vecinos.CrearPorOmilAsync(User.Id(), dto, ct),
            alta => CreatedAtAction(nameof(ObtenerVecino), new { id = alta.Id }, alta));
    }

    /// <summary>
    /// Entrega una clave temporal a un vecino sin clave propia (T-07): se agregó su correo después del
    /// alta o perdió la clave temporal antes de usarla.
    /// </summary>
    /// <response code="409">Sin correo, o la persona ya tiene su propia contraseña.</response>
    [HttpPost("vecinos/{id:int}/acceso")]
    [ProducesResponseType(typeof(AccesoEntregadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> EntregarAcceso(int id, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return this.Responder(await _vecinos.EntregarAccesoAsync(User.Id(), id, ct), Ok);
    }

    /// <summary>
    /// La OMIL corrige los datos personales de un vecino a su pedido (T-06). Cambiar el RUN o el correo
    /// exige un motivo; los consentimientos no se tocan. Cambiar la comuna de un vecino aprobado lo devuelve a
    /// Pendiente para revalidar su residencia. Queda en AuditoriaAccesoDatos.
    /// </summary>
    [HttpPut("vecinos/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RectificarVecino(int id, RectificarVecinoDto dto, CancellationToken ct) =>
        this.Responder(await _datosTitular.RectificarPorOmilAsync(User.Id(), id, dto, ct), _ => NoContent());

    /// <summary>
    /// Registra la autorización (o su retiro) para compartir el contacto con empresas, firmada en la oficina
    /// por una persona que no tiene clave propia. Quien la tiene decide en su cuenta.
    /// </summary>
    /// <response code="409">La persona tiene clave propia, la decisión ya está registrada o falta la autorización de datos.</response>
    [HttpPut("vecinos/{id:int}/contacto-empresas")]
    [ProducesResponseType(typeof(EstadoConsentimientoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> RegistrarContactoEmpresas(
        int id, [FromBody] AutorizacionContactoPresencialDto dto, CancellationToken ct) =>
        this.Responder(await _consentimientos.RegistrarContactoPresencialAsync(User.Id(), id, dto, ct), Ok);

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
        [FromQuery, AllowedValues("Pendiente", "Aprobada", "Rechazada", "Todos", ErrorMessage = "Estado no válido. Use: Pendiente, Aprobada, Rechazada o Todos.")] string estado = "Pendiente",
        [FromQuery, Range(1, int.MaxValue, ErrorMessage = "La página debe ser 1 o mayor.")] int pagina = 1,
        [FromQuery, Range(1, 50, ErrorMessage = "El tamaño de página debe estar entre 1 y 50.")] int tamanoPagina = 20,
        CancellationToken ct = default) =>
        Ok(await _admin.ListarEmpresasAsync(User.Id(), estado, pagina, tamanoPagina, ct));

    /// <summary>Detalle de la empresa con sus usuarios y el historial de validaciones.</summary>
    [HttpGet("empresas/{id:int}")]
    [ProducesResponseType(typeof(EmpresaDetalleAdminDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> ObtenerEmpresa(int id, CancellationToken ct) =>
        this.Responder(await _admin.ObtenerEmpresaAsync(User.Id(), id, ct), Ok);

    /// <summary>
    /// Alta presencial de una empresa con su primer administrador (T-07). Queda aprobada y con el ejecutivo
    /// como autor; la respuesta incluye una clave temporal que no se vuelve a mostrar.
    /// </summary>
    /// <response code="409">El RUT, el RUN o el correo ya está registrado.</response>
    [HttpPost("empresas")]
    [ProducesResponseType(typeof(AccesoEntregadoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> CrearEmpresa(AltaEmpresaOmilDto dto, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";   // lleva la clave temporal
        return this.Responder(await _empresas.CrearPorOmilAsync(User.Id(), dto, ct),
            alta => CreatedAtAction(nameof(ObtenerEmpresa), new { id = alta.Id }, alta));
    }

    /// <summary>
    /// Alta presencial de un administrador o reclutador en una empresa aprobada (T-07). Queda con el
    /// ejecutivo como autor; la respuesta incluye una clave temporal que no se vuelve a mostrar.
    /// </summary>
    /// <response code="409">La empresa no está aprobada, o el RUN o el correo ya está registrado.</response>
    [HttpPost("empresas/{id:int}/usuarios")]
    [ProducesResponseType(typeof(AccesoEntregadoDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> CrearUsuarioEmpresa(int id, AltaUsuarioEmpresaOmilDto dto, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";   // lleva la clave temporal
        return this.Responder(await _empresas.CrearUsuarioPorOmilAsync(User.Id(), id, dto, ct),
            alta => CreatedAtAction(nameof(ObtenerEmpresa), new { id }, alta));
    }

    /// <summary>Entrega otra clave temporal a un usuario de la empresa que aún no crea la suya (T-07).</summary>
    /// <response code="409">La persona ya tiene su propia contraseña.</response>
    [HttpPost("empresas/{id:int}/usuarios/{usuarioId:int}/acceso")]
    [ProducesResponseType(typeof(AccesoEntregadoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> EntregarAccesoEmpresa(int id, int usuarioId, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        return this.Responder(await _empresas.EntregarAccesoAsync(User.Id(), id, usuarioId, ct), Ok);
    }

    /// <summary>
    /// La OMIL corrige el perfil de una empresa a su pedido (T-06): razón social, rubro, tipo,
    /// beneficios, reseña, modalidad y teléfono de contacto. Nunca el RUT, los correos ni el estado. Queda auditado.
    /// </summary>
    [HttpPut("empresas/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> RectificarEmpresa(int id, ActualizarEmpresaDto dto, CancellationToken ct) =>
        this.Responder(await _empresas.RectificarPorOmilAsync(User.Id(), id, dto, ct), _ => NoContent());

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

    /// <summary>Solicitudes nuevas pendientes de gestión OMIL.</summary>
    [HttpGet("solicitudes-talento")]
    [ProducesResponseType(typeof(IReadOnlyList<SolicitudTalentoAdminDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult> ListarSolicitudesTalento(CancellationToken ct) =>
        Ok(await _solicitudesTalento.ListarPendientesAsync(ct));

    /// <summary>Inicia la gestión OMIL y habilita el acceso al CV ciego anónimo, sin liberar PII.</summary>
    [HttpPatch("solicitudes-talento/{id:int}/autorizar")]
    [ProducesResponseType(typeof(SolicitudTalentoAutorizadaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> AutorizarSolicitudTalento(int id, CancellationToken ct) =>
        this.Responder(await _solicitudesTalento.AutorizarAsync(User.Id(), id, ct), Ok);
}
