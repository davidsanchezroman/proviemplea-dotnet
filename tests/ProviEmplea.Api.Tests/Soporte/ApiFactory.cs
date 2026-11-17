using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProviEmplea.Data;

namespace ProviEmplea.Api.Tests.Soporte;

/// <summary>
/// Levanta la API real en memoria (rutas, validación de modelo, filtros) con una BD EF InMemory
/// y un directorio temporal de comprobantes. Cada instancia usa su propia BD.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _nombreBd = Guid.NewGuid().ToString();

    public string DirectorioComprobantes { get; } =
        Path.Combine(Path.GetTempPath(), "proviemplea-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Almacenamiento:RutaComprobantes", DirectorioComprobantes);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.AddDbContext<ApplicationDbContext>(o => o.UseInMemoryDatabase(_nombreBd));
        });
    }

    public int SembrarComunas()
    {
        using var scope = Services.CreateScope();
        return DatosPrueba.SembrarComunas(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(DirectorioComprobantes))
            Directory.Delete(DirectorioComprobantes, recursive: true);
    }
}
