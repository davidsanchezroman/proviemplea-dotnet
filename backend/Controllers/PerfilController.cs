using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Auth;
using ProviEmplea.DTOs;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

/// <summary>
/// CV ciego del vecino autenticado. El id sale del token, nunca de la URL:
/// un vecino no puede leer ni modificar el perfil de otro.
/// </summary>
[ApiController]
[Route("api/vecinos/me/perfil")]
[Authorize(Roles = Roles.Vecino)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class PerfilController : ControllerBase
{
    private readonly IPerfilService _perfilService;

    public PerfilController(IPerfilService perfilService)
    {
        _perfilService = perfilService;
    }

    /// <summary>Obtiene el perfil profesional del vecino autenticado.</summary>
    /// <response code="404">El vecino aún no crea su perfil.</response>
    [HttpGet]
    [ProducesResponseType(typeof(PerfilProfesionalRespuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PerfilProfesionalRespuestaDto>> Obtener(CancellationToken ct)
    {
        var perfil = await _perfilService.ObtenerAsync(User.Id(), ct);
        return perfil is null
            ? Problem("Aún no has creado tu perfil profesional.", statusCode: StatusCodes.Status404NotFound)
            : Ok(perfil);
    }

    /// <summary>Crea o actualiza el perfil profesional (CV ciego) del vecino autenticado.</summary>
    /// <response code="201">Perfil creado.</response>
    /// <response code="200">Perfil actualizado.</response>
    /// <response code="400">Datos inválidos o con información personal.</response>
    [HttpPut]
    [ProducesResponseType(typeof(PerfilProfesionalRespuestaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(PerfilProfesionalRespuestaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PerfilProfesionalRespuestaDto>> Guardar([FromBody] PerfilProfesionalDto dto, CancellationToken ct)
    {
        var resultado = await _perfilService.GuardarAsync(User.Id(), dto, ct);

        if (resultado.UsuarioNoHabilitado)
            return Problem("Tu cuenta no está habilitada para crear un perfil.", statusCode: StatusCodes.Status403Forbidden);

        if (resultado.ErroresValidacion is not null)
        {
            foreach (var (campo, mensajes) in resultado.ErroresValidacion)
                foreach (var mensaje in mensajes)
                    ModelState.AddModelError(campo, mensaje);
            return ValidationProblem(ModelState);
        }

        return resultado.Creado
            ? StatusCode(StatusCodes.Status201Created, resultado.Perfil)
            : Ok(resultado.Perfil);
    }
}
