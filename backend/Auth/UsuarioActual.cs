using System.Security.Claims;

namespace ProviEmplea.Auth;

public static class UsuarioActual
{
    /// <summary>Id del usuario autenticado (claim "sub"). Solo usar en endpoints con [Authorize].</summary>
    public static int Id(this ClaimsPrincipal usuario) =>
        int.TryParse(usuario.FindFirstValue("sub"), out var id)
            ? id
            : throw new InvalidOperationException("El token no contiene un id de usuario válido.");
}
