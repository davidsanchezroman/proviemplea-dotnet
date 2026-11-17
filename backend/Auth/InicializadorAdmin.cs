using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProviEmplea.Data;
using ProviEmplea.Models;
using ProviEmplea.Validation;

namespace ProviEmplea.Auth;

/// <summary>
/// Crea el primer administrador OMIL al iniciar la API si se configuró AdminInicial (variables
/// ADMIN_* en .env). No hace nada si el correo o el RUN ya existen. Sin este paso no habría quién
/// apruebe cuentas, y la contraseña no debe quedar en una migración versionada.
/// </summary>
public static class InicializadorAdmin
{
    public const string Seccion = "AdminInicial";
    public const int LargoMinimoPassword = 12;

    public static async Task InicializarAdminAsync(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(InicializadorAdmin));
        try
        {
            using var scope = app.Services.CreateScope();
            await CrearAdminSiFaltaAsync(
                scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
                scope.ServiceProvider.GetRequiredService<IPasswordHasher<Usuario>>(),
                app.Configuration.GetSection(Seccion),
                logger);
        }
        catch (Exception ex)
        {
            // La API debe arrancar aunque la BD aún no esté lista; se reintenta en el próximo inicio.
            logger.LogError(ex, "No se pudo crear el administrador OMIL inicial");
        }
    }

    /// <summary>Devuelve true si creó el administrador.</summary>
    public static async Task<bool> CrearAdminSiFaltaAsync(
        ApplicationDbContext db, IPasswordHasher<Usuario> hasher, IConfiguration config, ILogger logger, CancellationToken ct = default)
    {
        var email = config["Email"]?.Trim().ToLowerInvariant();
        var password = config["Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return false;

        var run = RunChileno.Normalizar(config["Run"]);
        if (run is null || password.Length < LargoMinimoPassword)
        {
            logger.LogError("AdminInicial inválido: se requiere un RUN válido y una contraseña de al menos {Largo} caracteres. No se creó el administrador.",
                LargoMinimoPassword);
            return false;
        }

        if (await db.Usuarios.AnyAsync(u => u.Email == email || u.Run == run, ct)) return false;

        var comunaId = await db.Comunas.OrderByDescending(c => c.EsProvidencia).Select(c => (int?)c.Id).FirstOrDefaultAsync(ct);
        if (comunaId is null)
        {
            logger.LogWarning("No hay comunas cargadas; no se pudo crear el administrador inicial.");
            return false;
        }

        var admin = new Usuario
        {
            Run = run,
            NombreCompleto = config["NombreCompleto"] is { Length: > 0 } nombre ? nombre : "Administrador OMIL",
            Email = email,
            ComunaId = comunaId.Value,
            TipoUsuario = Roles.AdminOmil,
            EstadoValidacion = EstadosValidacion.Aprobada,
        };
        admin.PasswordHash = hasher.HashPassword(admin, password);
        db.Usuarios.Add(admin);
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Administrador OMIL inicial creado (usuario {UsuarioId})", admin.Id);
        return true;
    }
}
