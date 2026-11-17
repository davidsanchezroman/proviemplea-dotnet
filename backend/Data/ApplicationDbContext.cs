using Microsoft.EntityFrameworkCore;
using ProviEmplea.Models;

namespace ProviEmplea.Data;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options) { }

    public DbSet<Region> Regiones => Set<Region>();
    public DbSet<Comuna> Comunas => Set<Comuna>();
    public DbSet<CategoriaEmpleo> CategoriasEmpleo => Set<CategoriaEmpleo>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<PerfilLaboral> PerfilesLaborales => Set<PerfilLaboral>();
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<OfertaLaboral> OfertasLaborales => Set<OfertaLaboral>();
    public DbSet<Postulacion> Postulaciones => Set<Postulacion>();
    public DbSet<ComprobanteResidencia> ComprobantesResidencia => Set<ComprobanteResidencia>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Restricción única para evitar postulaciones duplicadas del mismo perfil a la misma oferta
        modelBuilder.Entity<Postulacion>()
            .HasIndex(p => new { p.OfertaLaboralId, p.PerfilLaboralId })
            .IsUnique();
    }
}