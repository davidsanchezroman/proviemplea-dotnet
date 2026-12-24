using Microsoft.AspNetCore.Mvc;
using ProviEmplea.Services;

namespace ProviEmplea.Controllers;

public static class ResultadoExtensions
{
    /// <summary>Traduce un Resultado de servicio a la respuesta HTTP correspondiente.</summary>
    public static ActionResult Responder<T>(this ControllerBase c, Resultado<T> r, Func<T, ActionResult> siExito)
    {
        switch (r.Error)
        {
            case null:
                return siExito(r.Valor!);
            case TipoError.Validacion:
                c.ModelState.AddModelError(r.Campo ?? string.Empty, r.Mensaje!);
                return c.ValidationProblem(c.ModelState);
            case TipoError.Conflicto:
                return c.Problem(r.Mensaje, statusCode: StatusCodes.Status409Conflict, title: "Conflicto");
            case TipoError.Prohibido:
                return c.Problem(r.Mensaje, statusCode: StatusCodes.Status403Forbidden, title: "Acción no permitida");
            default:
                return c.Problem(r.Mensaje, statusCode: StatusCodes.Status404NotFound, title: "No encontrado");
        }
    }

    /// <summary>Respuesta de guardar el perfil: la comparten el vecino y la OMIL (T-06).</summary>
    public static ActionResult ResponderPerfil(this ControllerBase c, ResultadoPerfil r)
    {
        if (r.UsuarioNoHabilitado)
            return c.Problem("La cuenta no está habilitada para crear un perfil.", statusCode: StatusCodes.Status403Forbidden);

        if (r.ErroresValidacion is not null)
        {
            foreach (var (campo, mensajes) in r.ErroresValidacion)
                foreach (var mensaje in mensajes)
                    c.ModelState.AddModelError(campo, mensaje);
            return c.ValidationProblem(c.ModelState);
        }

        return r.Creado ? c.StatusCode(StatusCodes.Status201Created, r.Perfil) : c.Ok(r.Perfil);
    }
}
