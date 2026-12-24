using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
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
    private readonly IReadOnlyDictionary<string, string?> _ajustes;

    /// <param name="ajustes">Configuración adicional (p. ej. AdminInicial:Email).</param>
    public ApiFactory(IReadOnlyDictionary<string, string?>? ajustes = null) => _ajustes = ajustes ?? new Dictionary<string, string?>();

    public string DirectorioComprobantes { get; } =
        Path.Combine(Path.GetTempPath(), "proviemplea-tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Almacenamiento:RutaComprobantes", DirectorioComprobantes);
        builder.UseSetting("Jwt:Key", ClaveJwtPruebas);
        foreach (var (clave, valor) in _ajustes)
            builder.UseSetting(clave, valor);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ApplicationDbContext>>();
            services.RemoveAll<ApplicationDbContext>();
            // ContextoPruebas reproduce vw_cv_ciego, que la BD en memoria no puede ejecutar.
            services.AddDbContext<ApplicationDbContext, ContextoPruebas>(o => o.UseInMemoryDatabase(_nombreBd));
        });
    }

    /// <summary>Clave solo para pruebas (la real viene de JWT_KEY en .env).</summary>
    public const string ClaveJwtPruebas = "clave-de-pruebas-proviemplea-con-mas-de-32-bytes";

    public int SembrarComunas()
    {
        using var scope = Services.CreateScope();
        return DatosPrueba.SembrarComunas(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    public int SembrarRubros()
    {
        using var scope = Services.CreateScope();
        return DatosPrueba.SembrarRubros(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    public int CrearUsuario(string email, string password, string tipo = "Vecino",
        string estado = "Pendiente", bool activo = true, string nombre = "María José Pérez")
    {
        using var scope = Services.CreateScope();
        return DatosPrueba.CrearUsuario(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
            email, password, tipo, estado, activo, nombre);
    }

    public void EnBd(Action<ApplicationDbContext> accion)
    {
        using var scope = Services.CreateScope();
        accion(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>Cliente HTTP con el token del usuario indicado en el header Authorization.</summary>
    public async Task<HttpClient> ClienteAutenticadoAsync(string email, string password)
    {
        var cliente = CreateClient();
        var respuesta = await cliente.PostAsJsonAsync("/api/auth/login", new { email, password });
        respuesta.EnsureSuccessStatusCode();
        var sesion = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", sesion.GetProperty("token").GetString());
        return cliente;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(DirectorioComprobantes))
            Directory.Delete(DirectorioComprobantes, recursive: true);
    }
}
