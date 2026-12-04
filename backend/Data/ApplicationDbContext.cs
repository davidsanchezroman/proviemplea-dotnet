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
    public DbSet<HistorialEtapaSolicitud> HistorialEtapasSolicitud => Set<HistorialEtapaSolicitud>();
    public DbSet<ComprobanteResidencia> ComprobantesResidencia => Set<ComprobanteResidencia>();
    public DbSet<UsuarioEmpresa> UsuariosEmpresa => Set<UsuarioEmpresa>();
    public DbSet<ValidacionCuenta> ValidacionesCuenta => Set<ValidacionCuenta>();
    public DbSet<Consentimiento> Consentimientos => Set<Consentimiento>();
    public DbSet<AuditoriaAccesoDatos> AuditoriaAccesoDatos => Set<AuditoriaAccesoDatos>();
    public DbSet<SolicitudAnonimizacion> SolicitudesAnonimizacion => Set<SolicitudAnonimizacion>();

    /// <summary>Vitrina anonimizada (vw_cv_ciego). Solo lectura.</summary>
    public DbSet<TalentoVitrina> Vitrina => Set<TalentoVitrina>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Restricción única para evitar postulaciones duplicadas del mismo perfil a la misma oferta
        modelBuilder.Entity<Postulacion>()
            .HasIndex(p => new { p.OfertaLaboralId, p.PerfilLaboralId })
            .IsUnique();

        modelBuilder.Entity<SolicitudTalento>(e =>
        {
            e.ToTable("SolicitudesTalento");
            e.Property(s => s.Estado).HasMaxLength(30)
                .HasDefaultValue(EstadosSolicitudTalento.PendienteOmil)
                .IsConcurrencyToken();
            e.Property(s => s.ProcesoActivo).HasDefaultValue(true);
            e.HasOne(s => s.Empresa).WithMany(em => em.SolicitudesTalento)
                .HasForeignKey(s => s.EmpresaId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(s => s.PerfilLaboral).WithMany(p => p.SolicitudesTalento)
                .HasForeignKey(s => s.PerfilLaboralId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(s => new { s.EmpresaId, s.PerfilLaboralId })
                .IsUnique()
                .HasFilter("[ProcesoActivo] = 1");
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

        modelBuilder.Entity<HistorialEtapaSolicitud>(e =>
        {
            e.ToTable("HistorialEtapasSolicitud");
            e.Property(h => h.EstadoAnterior).HasMaxLength(30);
            e.Property(h => h.EstadoNuevo).HasMaxLength(30);
            e.Property(h => h.Motivo).HasMaxLength(500);
            e.Property(h => h.FechaUtc).HasDefaultValueSql("TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00')");
            e.HasOne(h => h.SolicitudTalento).WithMany(s => s.Historial)
                .HasForeignKey(h => h.SolicitudTalentoId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<Usuario>().WithMany().HasForeignKey(h => h.ActorUsuarioId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(h => new { h.SolicitudTalentoId, h.FechaUtc })
                .HasDatabaseName("IX_HistorialEtapasSolicitud_Solicitud");
            e.HasIndex(h => new { h.EstadoNuevo, h.FechaUtc })
                .HasDatabaseName("IX_HistorialEtapasSolicitud_EstadoNuevo");
        });

        modelBuilder.Entity<SolicitudAnonimizacion>(e =>
        {
            e.ToTable("SolicitudesAnonimizacion");
            e.HasOne(a => a.Usuario).WithMany().HasForeignKey(a => a.UsuarioId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<Usuario>().WithMany().HasForeignKey(a => a.AdminId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
