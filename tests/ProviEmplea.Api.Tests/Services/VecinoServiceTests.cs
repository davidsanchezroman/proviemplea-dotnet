using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ProviEmplea.Api.Tests.Soporte;
using ProviEmplea.Data;
using ProviEmplea.DTOs;
using ProviEmplea.Models;
using ProviEmplea.Services;

namespace ProviEmplea.Api.Tests.Services;

/// <summary>Reglas de negocio del registro (RF_01) contra una BD en memoria y archivos en disco temporal.</summary>
public sealed class VecinoServiceTests : IDisposable
{
    private const string Clave = "Clave2026!";

    private readonly ApplicationDbContext _db;
    private readonly string _directorio;
    private readonly VecinoService _servicio;
    private readonly IAlmacenamientoComprobantes _almacenamiento;
    private readonly int _providenciaId;

    public VecinoServiceTests()
    {
        _db = new ApplicationDbContext(new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
        _providenciaId = DatosPrueba.SembrarComunas(_db);

        _directorio = Path.Combine(Path.GetTempPath(), "proviemplea-tests", Guid.NewGuid().ToString("N"));
        var opciones = Options.Create(new AlmacenamientoOptions { RutaComprobantes = _directorio });
        _almacenamiento = new AlmacenamientoLocalComprobantes(opciones, new EntornoFalso());

        _servicio = new VecinoService(_db, _almacenamiento, new PasswordHasher<Usuario>(), opciones,
            Options.Create(new PrivacidadOptions()), TimeProvider.System, NullLogger<VecinoService>.Instance);
    }

    public void Dispose()
    {
        _db.Dispose();
        if (Directory.Exists(_directorio)) Directory.Delete(_directorio, recursive: true);
    }

    private RegistroVecinoDto Dto(string run = "12.345.678-5", string email = "Vecina@Test.cl",
        byte[]? archivo = null, string nombreArchivo = "boleta.pdf", int? comunaId = null) => new()
    {
        Run = run,
        NombreCompleto = "  Vecina Prueba  ",
        Email = email,
        Password = Clave,
        ComunaId = comunaId ?? _providenciaId,
        AceptaTratamientoDatos = true,
        Comprobante = Archivos.ComoFormFile(archivo ?? Archivos.Pdf, nombreArchivo),
    };

    private string[] ArchivosGuardados() =>
        Directory.Exists(_directorio) ? Directory.GetFiles(_directorio) : [];

    [Fact]
    public async Task Registro_valido_crea_cuenta_pendiente_con_datos_normalizados()
    {
        var resultado = await _servicio.RegistrarAsync(Dto());

        Assert.Null(resultado.Error);
        Assert.Equal(EstadosValidacion.Pendiente, resultado.Vecino!.EstadoValidacion);

        var usuario = await _db.Usuarios.Include(u => u.ComprobantesResidencia).SingleAsync();
        Assert.Equal("12345678-5", usuario.Run);
        Assert.Equal("vecina@test.cl", usuario.Email);
        Assert.Equal("Vecina Prueba", usuario.NombreCompleto);
        Assert.Equal("Vecino", usuario.TipoUsuario);
        Assert.Equal(EstadosValidacion.Pendiente, usuario.EstadoValidacion);
    }

    [Fact]
    public async Task Registro_valido_guarda_la_contrasena_hasheada()
    {
        await _servicio.RegistrarAsync(Dto());

        var usuario = await _db.Usuarios.SingleAsync();
        Assert.NotNull(usuario.PasswordHash);
        Assert.DoesNotContain(Clave, usuario.PasswordHash);
        Assert.Equal(PasswordVerificationResult.Success,
            new PasswordHasher<Usuario>().VerifyHashedPassword(usuario, usuario.PasswordHash!, Clave));
    }

    [Theory]
    [InlineData("pdf", "application/pdf", ".pdf")]
    [InlineData("png", "image/png", ".png")]
    [InlineData("jpeg", "image/jpeg", ".jpg")]
    public async Task Registro_valido_guarda_el_comprobante_con_nombre_generado(string tipo, string contentType, string extension)
    {
        var contenido = tipo switch { "png" => Archivos.Png, "jpeg" => Archivos.Jpeg, _ => Archivos.Pdf };

        await _servicio.RegistrarAsync(Dto(archivo: contenido, nombreArchivo: "../../mi comprobante" + extension));

        var comprobante = await _db.ComprobantesResidencia.SingleAsync();
        Assert.Equal(contentType, comprobante.TipoContenido);
        Assert.Equal(contenido.Length, comprobante.TamanoBytes);
        Assert.Equal("mi comprobante" + extension, comprobante.NombreArchivoOriginal); // sin la ruta enviada
        Assert.Matches("^[0-9a-f]{32}" + System.Text.RegularExpressions.Regex.Escape(extension) + "$", comprobante.RutaAlmacenamiento);

        var guardado = Assert.Single(ArchivosGuardados());
        Assert.Equal(comprobante.RutaAlmacenamiento, Path.GetFileName(guardado));
        Assert.Equal(contenido, await File.ReadAllBytesAsync(guardado));
    }

    [Fact]
    public async Task Comuna_inexistente_se_rechaza_sin_guardar_nada()
    {
        var resultado = await _servicio.RegistrarAsync(Dto(comunaId: 99999));

        Assert.Equal(ErrorRegistro.ComunaInexistente, resultado.Error);
        Assert.Empty(_db.Usuarios);
        Assert.Empty(ArchivosGuardados());
    }

    [Fact]
    public async Task Ejecutable_renombrado_como_pdf_se_rechaza()
    {
        var resultado = await _servicio.RegistrarAsync(Dto(archivo: Archivos.ExeDisfrazado, nombreArchivo: "boleta.pdf"));

        Assert.Equal(ErrorRegistro.ArchivoInvalido, resultado.Error);
        Assert.Empty(_db.Usuarios);
        Assert.Empty(ArchivosGuardados());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5 * 1024 * 1024 + 1)]
    public async Task Archivo_vacio_o_mayor_a_5MB_se_rechaza(int tamano)
    {
        var resultado = await _servicio.RegistrarAsync(Dto(archivo: Archivos.PdfDeTamano(tamano)));

        Assert.Equal(ErrorRegistro.ArchivoInvalido, resultado.Error);
        Assert.Empty(ArchivosGuardados());
    }

    [Fact]
    public async Task Archivo_de_exactamente_5MB_se_acepta()
    {
        var resultado = await _servicio.RegistrarAsync(Dto(archivo: Archivos.PdfDeTamano(5 * 1024 * 1024)));

        Assert.Null(resultado.Error);
    }

    [Fact]
    public async Task Almacenamiento_local_abre_y_elimina_archivos_de_forma_idempotente()
    {
        var tipo = new TipoArchivo("application/pdf", ".pdf");
        var nombre = await _almacenamiento.GuardarAsync(Archivos.ComoFormFile(Archivos.Pdf, "comprobante.pdf"), tipo);

        await using (var lectura = await _almacenamiento.AbrirLecturaAsync(nombre))
        {
            Assert.NotNull(lectura);
            using var contenido = new MemoryStream();
            await lectura!.CopyToAsync(contenido);
            Assert.Equal(Archivos.Pdf, contenido.ToArray());
        }

        await _almacenamiento.EliminarAsync(nombre);
        await _almacenamiento.EliminarAsync(nombre);
        Assert.Null(await _almacenamiento.AbrirLecturaAsync(nombre));
    }

    [Theory]
    [InlineData("12345678-5", "otra@test.cl")]      // mismo RUN en otro formato
    [InlineData("11.111.111-1", "VECINA@test.cl")]  // mismo correo con otras mayúsculas
    public async Task Cuenta_repetida_se_rechaza_sin_revelar_que_dato_existe(string run, string email)
    {
        await _servicio.RegistrarAsync(Dto());

        var resultado = await _servicio.RegistrarAsync(Dto(run: run, email: email));

        Assert.Equal(ErrorRegistro.CuentaExistente, resultado.Error);
        Assert.Equal("Ya existe una cuenta registrada con ese RUN o correo.", resultado.Mensaje);
        Assert.Single(_db.Usuarios);
        Assert.Single(ArchivosGuardados()); // el segundo intento no deja archivo huérfano
    }

    private sealed class EntornoFalso : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "ProviEmplea.Api.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Testing";
    }
}
