using ProviEmplea.Models;

namespace ProviEmplea.Services;

public interface ITokenService
{
    /// <summary>Emite un JWT con el id (sub) y el rol (TipoUsuario) del usuario.</summary>
    (string Token, DateTime ExpiraEnUtc) Emitir(Usuario usuario);
}
