using Microsoft.EntityFrameworkCore;
using ProviEmplea.Models;

namespace ProviEmplea.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    /// <summary>Para contextos derivados (p. ej. el de pruebas con BD en memoria).</summary>
    protected ApplicationDbContext(DbContextOptions options) : base(options) { }

    public DbSet<Region> Regiones => Set<Region>();
    public DbSet<Comuna> Comunas => Set<Comuna>();
    public DbSet<CategoriaEmpleo> CategoriasEmpleo => Set<CategoriaEmpleo>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<PerfilLaboral> PerfilesLaborales => Set<PerfilLaboral>();
    public DbSet<AntecedenteEducacional> AntecedentesEducacionales => Set<AntecedenteEducacional>();
    public DbSet<ExperienciaLaboral> ExperienciasLaborales => Set<ExperienciaLaboral>();
    public DbSet<IdiomaPerfil> IdiomasPerfil => Set<IdiomaPerfil>();
    public DbSet<CursoComplementario> CursosComplementarios => Set<CursoComplementario>();
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<OfertaLaboral> OfertasLaborales => Set<OfertaLaboral>();
    public DbSet<Postulacion> Postulaciones => Set<Postulacion>();
    public DbSet<SolicitudTalento> SolicitudesTalento => Set<SolicitudTalento>();
    public DbSet<BitacoraIntermediacion> BitacoraIntermediacion => Set<BitacoraIntermediacion>();
    public DbSet<NotificacionIntermediacion> NotificacionesIntermediacion => Set<NotificacionIntermediacion>();
    public DbSet<AuditoriaAccesoPii> AuditoriaAccesosPii => Set<AuditoriaAccesoPii>();
    public DbSet<ComprobanteResidencia> ComprobantesResidencia => Set<ComprobanteResidencia>();
    public DbSet<UsuarioEmpresa> UsuariosEmpresa => Set<UsuarioEmpresa>();
    public DbSet<ValidacionCuenta> ValidacionesCuenta => Set<ValidacionCuenta>();
    public DbSet<Consentimiento> Consentimientos => Set<Consentimiento>();
    public DbSet<AuditoriaAccesoDatos> AuditoriaAccesoDatos => Set<AuditoriaAccesoDatos>();
    public DbSet<SolicitudAnonimizacion> SolicitudesAnonimizacion => Set<SolicitudAnonimizacion>();

    /// <summary>Vitrina anonimizada (vw_cv_ciego). Solo lectura.</summary>
    public DbSet<TalentoVitrina> Vitrina => Set<TalentoVitrina>();
    public DbSet<NotaInternaEmpresa> NotasInternasEmpresa => Set<NotaInternaEmpresa>();
    public DbSet<MensajeIntermediacion> MensajesIntermediacion => Set<MensajeIntermediacion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Restricción única para evitar postulaciones duplicadas del mismo perfil a la misma oferta
        modelBuilder.Entity<Postulacion>()
            .HasIndex(p => new { p.OfertaLaboralId, p.PerfilLaboralId })
            .IsUnique();

        modelBuilder.Entity<SolicitudTalento>(e =>
        {
            e.ToTable("SolicitudesTalento", table =>
            {
                table.HasCheckConstraint(
                    "CK_SolicitudesTalento_Estado",
                    "[Estado] IN (N'NuevaSolicitud', N'EnGestion', N'DerivadoEmpresa', N'Colocado', N'CerradoSinColocacion')");
                table.HasCheckConstraint(
                    "CK_SolicitudesTalento_MotivoCierre",
                    "[Estado] <> N'CerradoSinColocacion' OR ([MotivoCierre] IS NOT NULL AND LEN(LTRIM(RTRIM([MotivoCierre]))) >= 10)");
                table.HasCheckConstraint(
                    "CK_SolicitudesTalento_EtapaEmpresa",
                    "[EtapaEmpresa] IS NULL OR ([EtapaEmpresa] IN (N'Contactado', N'Entrevista', N'Seleccionado') "
                    + "AND [Estado] IN (N'DerivadoEmpresa', N'Colocado', N'CerradoSinColocacion'))");
            });
            e.Property(s => s.EtapaEmpresa).HasMaxLength(20);
            e.Property(s => s.Estado).HasMaxLength(30)
                .HasDefaultValue(EstadosSolicitudTalento.NuevaSolicitud)
                .IsConcurrencyToken();
            e.Property(s => s.ProcesoActivo).HasDefaultValue(true);
            e.Property(s => s.CargoReferencia).HasMaxLength(150);
            e.Property(s => s.MensajeEmpresa).HasMaxLength(1000);
            e.Property(s => s.MotivoCierre).HasMaxLength(500);
            e.Property(s => s.FechaUltimaActualizacionUtc)
                .HasDefaultValueSql("TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");
            e.HasOne(s => s.Empresa).WithMany(em => em.SolicitudesTalento)
                .HasForeignKey(s => s.EmpresaId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(s => s.PerfilLaboral).WithMany(p => p.SolicitudesTalento)
                .HasForeignKey(s => s.PerfilLaboralId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(s => s.EjecutivoOmilAsignado).WithMany()
                .HasForeignKey(s => s.IdEjecutivoOmilAsignado).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(s => s.ContactoCompartidoPor).WithMany()
                .HasForeignKey(s => s.ContactoCompartidoPorId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(s => new { s.EmpresaId, s.PerfilLaboralId })
                .IsUnique()
                .HasFilter("[ProcesoActivo] = 1");
        });

        modelBuilder.Entity<BitacoraIntermediacion>(e =>
        {
            e.ToTable("BitacoraIntermediacion");
            e.HasKey(b => b.Id);
            e.Property(b => b.ActorRol).HasMaxLength(20).IsRequired();
            e.Property(b => b.TipoAccion).HasMaxLength(30).IsRequired();
            e.Property(b => b.EstadoAnterior).HasMaxLength(30);
            e.Property(b => b.EstadoNuevo).HasMaxLength(30);
            e.Property(b => b.Observacion).HasMaxLength(1500).IsRequired();
            e.Property(b => b.ObservacionTalento).HasMaxLength(1000);
            e.HasOne(b => b.Solicitud).WithMany(s => s.Bitacora)
                .HasForeignKey(b => b.IdSolicitud).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(b => b.Actor).WithMany()
                .HasForeignKey(b => b.ActorUsuarioId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(b => new { b.IdSolicitud, b.FechaRegistro, b.Id });
        });

        modelBuilder.Entity<NotaInternaEmpresa>(e =>
        {
            e.ToTable("NotasInternasEmpresa", table => table.HasCheckConstraint(
                "CK_NotasInternasEmpresa_Texto", "LEN(LTRIM(RTRIM([Texto]))) >= 3"));
            e.Property(n => n.Texto).HasMaxLength(1000).IsRequired();
            e.HasOne(n => n.Solicitud).WithMany(s => s.NotasInternas)
                .HasForeignKey(n => n.IdSolicitud).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(n => n.Autor).WithMany()
                .HasForeignKey(n => n.AutorUsuarioId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(n => new { n.IdSolicitud, n.FechaUtc, n.Id });
        });

        modelBuilder.Entity<MensajeIntermediacion>(e =>
        {
            e.ToTable("MensajesIntermediacion", table =>
            {
                table.HasCheckConstraint(
                    "CK_MensajesIntermediacion_RolRemitente", "[RolRemitente] IN (N'Empresa', N'AdminOMIL')");
                table.HasCheckConstraint(
                    "CK_MensajesIntermediacion_Contenido", "LEN(LTRIM(RTRIM([Contenido]))) >= 2");
            });
            e.Property(m => m.RolRemitente).HasMaxLength(20).IsRequired();
            e.Property(m => m.Contenido).HasMaxLength(2000).IsRequired();
            e.HasOne(m => m.Solicitud).WithMany(s => s.Mensajes)
                .HasForeignKey(m => m.IdSolicitud).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(m => m.Remitente).WithMany()
                .HasForeignKey(m => m.RemitenteUsuarioId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(m => new { m.IdSolicitud, m.FechaEnvioUtc, m.Id });
        });

        modelBuilder.Entity<NotificacionIntermediacion>(e =>
        {
            e.ToTable("NotificacionesIntermediacion", table =>
            {
                table.HasCheckConstraint(
                    "CK_NotificacionesIntermediacion_Tipo",
                    "[Tipo] IN (N'NuevaSolicitud', N'CambioEstado', N'ActualizacionOMIL')");
                table.HasCheckConstraint(
                    "CK_NotificacionesIntermediacion_Lectura",
                    "([Leida] = 0 AND [FechaLecturaUtc] IS NULL) OR ([Leida] = 1 AND [FechaLecturaUtc] IS NOT NULL)");
            });
            e.HasKey(n => n.Id);
            e.Property(n => n.Tipo).HasMaxLength(30).IsRequired();
            e.Property(n => n.Titulo).HasMaxLength(150).IsRequired();
            e.Property(n => n.Mensaje).HasMaxLength(1000).IsRequired();
            e.HasOne(n => n.Solicitud).WithMany()
                .HasForeignKey(n => n.IdSolicitud).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(n => n.Usuario).WithMany()
                .HasForeignKey(n => n.UsuarioId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(n => new { n.UsuarioId, n.Leida, n.FechaUtc, n.Id });
            e.HasIndex(n => new { n.IdSolicitud, n.FechaUtc, n.Id });
        });

        modelBuilder.Entity<AuditoriaAccesoPii>(e =>
        {
            e.ToTable("AuditoriaAccesoPii");
            e.HasKey(a => a.Id);
            e.HasOne<Usuario>().WithMany().HasForeignKey(a => a.IdUsuarioOmil).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<PerfilLaboral>().WithMany().HasForeignKey(a => a.IdTalento).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<SolicitudTalento>().WithMany().HasForeignKey(a => a.IdSolicitud).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(a => new { a.IdSolicitud, a.FechaAcceso });
        });

        // Miembros de empresa: PK = UsuarioId (un usuario, una empresa). Igual que en V7,
        // la FK a Empresas no borra en cascada (evita dos rutas de cascada en SQL Server).
        modelBuilder.Entity<UsuarioEmpresa>(e =>
        {
            e.ToTable("UsuariosEmpresa");
            e.HasKey(m => m.UsuarioId);
            e.HasOne(m => m.Usuario).WithOne(u => u.MembresiaEmpresa)
                .HasForeignKey<UsuarioEmpresa>(m => m.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.Empresa).WithMany(em => em.Miembros)
                .HasForeignKey(m => m.EmpresaId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<TalentoVitrina>().HasNoKey().ToView("vw_cv_ciego");

        modelBuilder.Entity<PerfilLaboral>()
            .Property(p => p.PortafolioUrl).HasMaxLength(500);

        modelBuilder.Entity<AntecedenteEducacional>(e =>
        {
            e.ToTable("AntecedentesEducacionales");
            e.HasOne(a => a.PerfilLaboral).WithMany(p => p.AntecedentesEducacionales)
                .HasForeignKey(a => a.PerfilLaboralId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExperienciaLaboral>(e =>
        {
            e.ToTable("ExperienciasLaborales");
            e.HasOne(a => a.PerfilLaboral).WithMany(p => p.ExperienciasLaborales)
                .HasForeignKey(a => a.PerfilLaboralId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IdiomaPerfil>(e =>
        {
            e.ToTable("IdiomasPerfil");
            e.Property(i => i.Nombre).HasMaxLength(50).IsRequired();
            e.Property(i => i.Nivel).HasMaxLength(40);
            e.HasOne(i => i.PerfilLaboral).WithMany(p => p.IdiomasPerfil)
                .HasForeignKey(i => i.PerfilLaboralId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CursoComplementario>(e =>
        {
            e.ToTable("CursosComplementarios");
            e.Property(c => c.Nombre).HasMaxLength(150).IsRequired();
            e.HasOne(c => c.PerfilLaboral).WithMany(p => p.CursosComplementarios)
                .HasForeignKey(c => c.PerfilLaboralId).OnDelete(DeleteBehavior.Cascade);
        });

        // Autor de un alta presencial (T-07), sin navegación: evita otra relación de Usuario consigo mismo.
        modelBuilder.Entity<Usuario>()
            .HasOne<Usuario>().WithMany().HasForeignKey(u => u.CreadoPorAdminId).OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<ValidacionCuenta>(e =>
        {
            e.ToTable("ValidacionesCuenta");
            e.HasOne(v => v.Admin).WithMany().HasForeignKey(v => v.AdminId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<Consentimiento>(e =>
        {
            e.ToTable("Consentimientos");
            e.HasOne(c => c.Usuario).WithMany(u => u.Consentimientos)
                .HasForeignKey(c => c.UsuarioId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(c => new { c.UsuarioId, c.Tipo, c.FechaUtc, c.Id });
        });

        modelBuilder.Entity<AuditoriaAccesoDatos>(e =>
        {
            e.ToTable("AuditoriaAccesoDatos");
            e.HasKey(a => a.Id);
            e.HasOne<Usuario>().WithMany().HasForeignKey(a => a.ActorUsuarioId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<SolicitudAnonimizacion>(e =>
        {
            e.ToTable("SolicitudesAnonimizacion");
            e.HasOne(a => a.Usuario).WithMany().HasForeignKey(a => a.UsuarioId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<Usuario>().WithMany().HasForeignKey(a => a.AdminId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
