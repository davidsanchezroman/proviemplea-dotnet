using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

/// <summary>Registro, perfil corporativo y subusuarios de empresas (PB_10, RF_03).</summary>
[ApiController]
[Route("api/empresas")]
public class EmpresasController : ControllerBase
{
    private readonly IEmpresaService _empresas;
    private readonly ISolicitudTalentoService _solicitudes;

    public EmpresasController(IEmpresaService empresas, ISolicitudTalentoService solicitudes)
    {
        _empresas = empresas;
        _solicitudes = solicitudes;
    }

    /// <summary>Registra una empresa y a su representante (Administrador). Ambos quedan en estado Pendiente.</summary>
    /// <response code="201">Empresa registrada; la OMIL debe validarla.</response>
    /// <response code="400">Datos inválidos, correo no corporativo, RUT inválido, rubro o comuna inexistente.</response>
    /// <response code="409">El RUT de la empresa, el RUN o el correo ya están registrados.</response>
    [HttpPost("registro")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(RegistroEmpresaRespuestaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Registrar([FromBody] RegistroEmpresaDto dto, CancellationToken ct) =>
        this.Responder(await _empresas.RegistrarAsync(dto, ct), r => StatusCode(StatusCodes.Status201Created, r));

    /// <summary>Perfil corporativo de la empresa del usuario autenticado.</summary>
    [HttpGet("me")]
    [Authorize(Roles = Roles.Empresa)]
    [ProducesResponseType(typeof(EmpresaPerfilDto), StatusCodes.Status200OK)]
    public async Task<ActionResult> Obtener(CancellationToken ct) =>
        this.Responder(await _empresas.ObtenerAsync(User.Id(), ct), Ok);

    /// <summary>Actualiza el perfil corporativo (solo Administrador). El RUT no se puede cambiar.</summary>
    [HttpPut("me")]
    [Authorize(Roles = Roles.Empresa)]
    [ProducesResponseType(typeof(EmpresaPerfilDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> Actualizar([FromBody] ActualizarEmpresaDto dto, CancellationToken ct) =>
        this.Responder(await _empresas.ActualizarAsync(User.Id(), dto, ct), Ok);

    /// <summary>Sube o reemplaza el logo de la empresa (solo Administrador; PNG o JPEG, máximo 1 MB).</summary>
    /// <response code="200">Perfil actualizado (tieneLogo = true).</response>
    /// <response code="400">Archivo vacío, mayor a 1 MB o que no es PNG ni JPEG.</response>
    /// <response code="403">El usuario no es Administrador de la empresa.</response>
    [HttpPut("me/logo")]
    [Authorize(Roles = Roles.Empresa)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(EmpresaService.TamanoMaximoLogo + 64 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = EmpresaService.TamanoMaximoLogo + 64 * 1024)]
    [ProducesResponseType(typeof(EmpresaPerfilDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> SubirLogo(IFormFile logo, CancellationToken ct) =>
        this.Responder(await _empresas.SubirLogoAsync(User.Id(), logo, ct), Ok);

    /// <summary>Logo de la empresa del usuario autenticado (cualquier miembro).</summary>
    /// <response code="404">La empresa no tiene logo.</response>
    [HttpGet("me/logo")]
    [Authorize(Roles = Roles.Empresa)]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK, "image/png", "image/jpeg")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> Logo(CancellationToken ct) =>
        this.Responder(await _empresas.AbrirLogoAsync(User.Id(), ct), archivo =>
        {
            Response.Headers.XContentTypeOptions = "nosniff";
            return File(archivo.Contenido, archivo.TipoContenido);
        });

    /// <summary>Usuarios de la empresa (solo Administrador: la lista incluye correos).</summary>
    [HttpGet("me/usuarios")]
    [Authorize(Roles = Roles.Empresa)]
    [ProducesResponseType(typeof(IReadOnlyList<MiembroEmpresaDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> ListarUsuarios(CancellationToken ct) =>
        this.Responder(await _empresas.ListarMiembrosAsync(User.Id(), ct), Ok);

    /// <summary>Agrega un reclutador de RR.HH. con correo del dominio de la empresa (solo Administrador).</summary>
    [HttpPost("me/usuarios")]
    [Authorize(Roles = Roles.Empresa)]
    [ProducesResponseType(typeof(MiembroEmpresaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> AgregarUsuario([FromBody] NuevoReclutadorDto dto, CancellationToken ct) =>
        this.Responder(await _empresas.AgregarReclutadorAsync(User.Id(), dto, ct), m => StatusCode(StatusCodes.Status201Created, m));

    /// <summary>Desactiva a otro miembro de la empresa; ya no podrá iniciar sesión (solo Administrador).</summary>
    [HttpDelete("me/usuarios/{usuarioId:int}")]
    [Authorize(Roles = Roles.Empresa)]
    [ProducesResponseType(typeof(MiembroEmpresaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> DesactivarUsuario(int usuarioId, CancellationToken ct) =>
        this.Responder(await _empresas.DesactivarMiembroAsync(User.Id(), usuarioId, ct), Ok);

    /// <summary>Cambia el rol de un miembro (solo Administrador; T-02, RF-EMP-02).</summary>
    /// <response code="400">Rol inválido, usuario desactivado o se quedaría sin administrador activo.</response>
    /// <response code="403">Quien llama no es Administrador.</response>
    /// <response code="404">El usuario no pertenece a la empresa.</response>
    [HttpPatch("me/usuarios/{usuarioId:int}/rol")]
    [Authorize(Roles = Roles.Empresa)]
    [ProducesResponseType(typeof(MiembroEmpresaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult> CambiarRol(int usuarioId, [FromBody] CambiarRolMiembroDto dto, CancellationToken ct) =>
        this.Responder(await _empresas.CambiarRolAsync(User.Id(), usuarioId, dto.Rol, ct), Ok);

    /// <summary>Solicita a la OMIL intermediar talentos seleccionados en la vitrina.</summary>
    /// <response code="201">Solicitudes registradas en estado Pendiente OMIL.</response>
    /// <response code="400">La lista está vacía, contiene duplicados o códigos no disponibles.</response>
    /// <response code="403">La empresa aún no ha sido aprobada por la OMIL.</response>
    /// <response code="409">Ya existe una solicitud activa para uno o más talentos.</response>
    [HttpPost("me/solicitudes-talento")]
    [Authorize(Roles = Roles.Empresa)]
    [ProducesResponseType(typeof(IReadOnlyList<SolicitudTalentoDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> SolicitarTalentos([FromBody] CrearSolicitudesTalentoDto dto, CancellationToken ct) =>
        this.Responder(await _solicitudes.CrearAsync(User.Id(), dto, ct),
            r => StatusCode(StatusCodes.Status201Created, r));

    /// <summary>Consulta el CV ciego tras autorización OMIL y mientras el proceso siga activo.</summary>
    [HttpGet("me/solicitudes-talento/{id:int}/cv-ciego")]
    [Authorize(Roles = Roles.Empresa)]
    [ProducesResponseType(typeof(TalentoDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult> ObtenerCvCiegoSolicitudTalento(int id, CancellationToken ct) =>
        this.Responder(await _solicitudes.ObtenerCvCiegoAsync(User.Id(), id, ct), Ok);
}
