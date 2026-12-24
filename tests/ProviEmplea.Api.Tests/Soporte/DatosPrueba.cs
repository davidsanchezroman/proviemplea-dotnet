using Microsoft.AspNetCore.Identity;
using ProviEmplea.Data;
using ProviEmplea.Models;
using ProviEmplea.Services;

namespace ProviEmplea.Api.Tests.Soporte;

public static class DatosPrueba
{
    /// <summary>Crea la región y tres comunas (si no existen); devuelve el Id de Providencia.</summary>
    public static int SembrarComunas(ApplicationDbContext db)
    {
        var existente = db.Comunas.FirstOrDefault(c => c.EsProvidencia);
        if (existente is not null) return existente.Id;

        var region = new Region { Nombre = "Metropolitana de Santiago" };
        var providencia = new Comuna { Nombre = "Providencia", EsProvidencia = true, Region = region };
        db.Comunas.AddRange(
            new Comuna { Nombre = "Ñuñoa", Region = region },
            providencia,
            new Comuna { Nombre = "Las Condes", Region = region });
        db.SaveChanges();
        return providencia.Id;
    }

    /// <summary>Crea los rubros "Tecnología" y "Otro" (si no existen); devuelve el Id de "Tecnología".</summary>
    public static int SembrarRubros(ApplicationDbContext db)
    {
        var existente = db.CategoriasEmpleo.FirstOrDefault(c => c.Nombre == "Tecnología");
        if (existente is not null) return existente.Id;

        var tecnologia = new CategoriaEmpleo { Nombre = "Tecnología" };
        db.CategoriasEmpleo.AddRange(new CategoriaEmpleo { Nombre = "Otro" }, tecnologia, new CategoriaEmpleo { Nombre = "Salud" });
        db.SaveChanges();
        return tecnologia.Id;
    }

    /// <summary>Crea un vecino con su perfil profesional (Aprobado por defecto, visible en la vitrina); devuelve el código de talento.</summary>
    public static string CrearVecinoConPerfil(ApplicationDbContext db, string email, string carrera, string nivel,
        int anos, string? competencias, string? idiomas, decimal? renta, bool ley21015 = false, bool activo = true, string estado = "Aprobada",
        string nombre = "Vecino Prueba", bool? consentimientoInclusion = null)
    {
        var usuarioId = CrearUsuario(db, email, "Clave2026!", estado: estado, activo: activo, nombre: nombre,
            consentimientoInclusion: consentimientoInclusion ?? ley21015);
        var perfil = new PerfilLaboral
        {
            UsuarioId = usuarioId,
            CarreraOcupacion = carrera,
            NivelEducacional = nivel,
            AnosExperiencia = anos,
            CompetenciasTecnicas = competencias,
            Idiomas = idiomas,
            PretensionRenta = renta,
            DiscapacidadLey21015 = ley21015,
        };
        if (!string.IsNullOrWhiteSpace(idiomas))
            foreach (var idioma in idiomas.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                perfil.IdiomasPerfil.Add(new IdiomaPerfil { Nombre = idioma });
        db.PerfilesLaborales.Add(perfil);
        db.SaveChanges();
        return CodigoTalento.Formatear(perfil.Id);
    }

    /// <summary>Crea una empresa con su usuario administrador (clave Clave2026!). Devuelve el Id de la empresa.</summary>
    public static int CrearEmpresa(ApplicationDbContext db, int rubro, string email, string rut, bool aprobada)
    {
        var estado = aprobada ? "Aprobada" : "Pendiente";
        var usuarioId = CrearUsuario(db, email, "Clave2026!", tipo: "Empresa", estado: estado);
        var empresa = new Empresa
        {
            UsuarioId = usuarioId,
            RutEmpresa = rut,
            RazonSocial = $"Empresa {rut}",
            SectorIndustrialId = rubro,
            EstadoValidacion = estado,
        };
        db.Empresas.Add(empresa);
        db.SaveChanges();
        db.UsuariosEmpresa.Add(new UsuarioEmpresa
        {
            UsuarioId = usuarioId,
            EmpresaId = empresa.Id,
            Rol = RolesEmpresa.Administrador,
        });
        db.SaveChanges();
        return empresa.Id;
    }

    /// <summary>Crea un usuario con contraseña hasheada (como lo haría el registro). Devuelve su Id.</summary>
    public static int CrearUsuario(ApplicationDbContext db, string email, string password,
        string tipo = "Vecino", string estado = "Pendiente", bool activo = true, string nombre = "María José Pérez",
        bool consentimientoDatos = true, bool consentimientoInclusion = false)
    {
        var usuario = new Usuario
        {
            Run = $"{Random.Shared.Next(10_000_000, 25_000_000)}-{Random.Shared.Next(0, 10)}",
            NombreCompleto = nombre,
            Email = email,
            ComunaId = SembrarComunas(db),
            TipoUsuario = tipo,
            EstadoValidacion = estado,
            Activo = activo,
        };
        usuario.PasswordHash = new PasswordHasher<Usuario>().HashPassword(usuario, password);
        db.Usuarios.Add(usuario);
        db.SaveChanges();
        var privacidad = new PrivacidadOptions();
        db.Consentimientos.Add(new Consentimiento
        {
            UsuarioId = usuario.Id,
            Tipo = TiposConsentimiento.DatosPersonales,
            Aceptado = consentimientoDatos,
            VersionDocumento = privacidad.Version,
            UrlDocumento = privacidad.UrlPolitica,
            TextoConsentimiento = privacidad.TextoConsentimientoDatos,
            FechaUtc = DateTime.UtcNow,
            Origen = "Prueba",
        });
        if (consentimientoInclusion)
            db.Consentimientos.Add(new Consentimiento
            {
                UsuarioId = usuario.Id,
                Tipo = TiposConsentimiento.InclusionLaboral,
                Aceptado = true,
                VersionDocumento = privacidad.Version,
                UrlDocumento = privacidad.UrlPolitica,
                TextoConsentimiento = privacidad.TextoConsentimientoInclusion,
                FechaUtc = DateTime.UtcNow,
                Origen = "Prueba",
            });
        db.SaveChanges();
        return usuario.Id;
    }

    /// <summary>El vecino autoriza compartir su contacto con empresas: sin esto la OMIL no puede derivar (regla OMIL 17/12).</summary>
    public static void AutorizarContacto(ApplicationDbContext db, string email)
    {
        var privacidad = new PrivacidadOptions();
        db.Consentimientos.Add(new Consentimiento
        {
            UsuarioId = db.Usuarios.Single(u => u.Email == email).Id,
            Tipo = TiposConsentimiento.ContactoEmpresas,
            Aceptado = true,
            VersionDocumento = privacidad.Version,
            UrlDocumento = privacidad.UrlPolitica,
            TextoConsentimiento = privacidad.TextoConsentimientoContacto,
            FechaUtc = DateTime.UtcNow,
            Origen = "Prueba",
        });
        db.SaveChanges();
    }
}
