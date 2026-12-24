using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using ProviEmplea.Auth;
using ProviEmplea.Models;

namespace ProviEmplea.Services;

public class TokenService : ITokenService
{
    /// <summary>Nombres cortos de claims (sin mapeo a URIs de Microsoft); el frontend los lee tal cual.</summary>
    public const string ClaimId = JwtRegisteredClaimNames.Sub;
    public const string ClaimRol = "role";

    private readonly JwtOptions _opciones;
    private readonly SigningCredentials _credenciales;
    private readonly TimeProvider _reloj;

    public TokenService(IOptions<JwtOptions> opciones, TimeProvider reloj)
    {
        _opciones = opciones.Value;
        _credenciales = new SigningCredentials(
            new SymmetricSecurityKey(_opciones.ObtenerClaveValidada()), SecurityAlgorithms.HmacSha256);
        _reloj = reloj;
    }

    public (string Token, DateTime ExpiraEnUtc) Emitir(Usuario usuario)
    {
        var ahora = _reloj.GetUtcNow().UtcDateTime;
        var expira = ahora.AddMinutes(_opciones.MinutosExpiracion);

        // Solo id y rol: el token viaja al navegador y no debe llevar PII.
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _opciones.Issuer,
            Audience = _opciones.Audience,
            IssuedAt = ahora,
            NotBefore = ahora,
            Expires = expira,
            SigningCredentials = _credenciales,
            Subject = new ClaimsIdentity(
            [
                new Claim(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
                new Claim(ClaimRol, usuario.TipoUsuario),
            ]),
        });

        return (token, expira);
    }
}
