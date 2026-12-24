using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Auth;
using ProviEmplea.Data;
using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Services;

/// <summary>El primer administrador OMIL se crea desde la configuración (ADMIN_* en .env), nunca desde el código.</summary>
public sealed class InicializadorAdminTests : IDisposable
{
    private const string Clave = "ClaveAdminSegura2026";

    private readonly ApplicationDbContext _db = new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
    private readonly PasswordHasher<Usuario> _hasher = new();

    public void Dispose() => _db.Dispose();

    private static IConfiguration Config(string? email = "OMIL@proviemplea.test", string? password = Clave, string? run = "16.000.000-7") =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Email"] = email, ["Password"] = password, ["Run"] = run, ["NombreCompleto"] = "Funcionaria OMIL",
        }).Build();

    private Task<bool> Ejecutar(IConfiguration config) =>
        InicializadorAdmin.CrearAdminSiFaltaAsync(_db, _hasher, config, NullLogger.Instance);

    [Fact]
    public async Task Crea_el_administrador_con_contrasena_hasheada_y_aprobado()
    {
        var providencia = DatosPrueba.SembrarComunas(_db);

        Assert.True(await Ejecutar(Config()));

        var admin = await _db.Usuarios.SingleAsync();
        Assert.Equal("omil@proviemplea.test", admin.Email);
        Assert.Equal("16000000-7", admin.Run);
        Assert.Equal("AdminOMIL", admin.TipoUsuario);
        Assert.Equal("Aprobada", admin.EstadoValidacion);
        Assert.Equal(providencia, admin.ComunaId);
        Assert.Equal(PasswordVerificationResult.Success, _hasher.VerifyHashedPassword(admin, admin.PasswordHash!, Clave));
    }

    [Fact]
    public async Task No_duplica_al_reiniciar()
    {
        DatosPrueba.SembrarComunas(_db);

        Assert.True(await Ejecutar(Config()));
        Assert.False(await Ejecutar(Config()));
        Assert.Single(_db.Usuarios);
    }

    [Theory]
    [InlineData(null, Clave, "16.000.000-7")]             // sin configurar: no hace nada
    [InlineData("omil@proviemplea.test", null, "16.000.000-7")]
    [InlineData("omil@proviemplea.test", "corta", "16.000.000-7")]   // < 12 caracteres
    [InlineData("omil@proviemplea.test", Clave, "16.000.000-1")]     // RUN inválido
    public async Task Configuracion_incompleta_o_insegura_no_crea_nada(string? email, string? password, string? run)
    {
        DatosPrueba.SembrarComunas(_db);

        Assert.False(await Ejecutar(Config(email, password, run)));
        Assert.Empty(_db.Usuarios);
    }

    [Fact]
    public async Task Sin_comunas_no_falla_ni_crea()
    {
        Assert.False(await Ejecutar(Config()));
        Assert.Empty(_db.Usuarios);
    }
}
