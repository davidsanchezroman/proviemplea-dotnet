using ProviEmplea.Validation;

namespace ProviEmplea.Api.Tests.Validation;

public class DetectorPiiTests
{
    private const string Nombre = "María José Pérez Soto";

    [Theory]
    [InlineData("C#")]
    [InlineData("SQL Server 2019")]
    [InlineData("Excel avanzado")]
    [InlineData("Inglés intermedio (B1)")]
    [InlineData("Ventas 2015-2020")]          // años: 8 dígitos, no es teléfono
    [InlineData("ISO 9001")]
    [InlineData("Licencia clase B")]
    [InlineData("Atención de público")]
    [InlineData("Josefina")]                  // "jose" no es palabra completa
    public void Texto_profesional_no_se_marca(string texto)
    {
        Assert.Null(DetectorPii.Detectar(texto, Nombre));
    }

    [Fact]
    public void Particulas_del_nombre_no_bloquean_textos_comunes()
    {
        Assert.Null(DetectorPii.Detectar("Gestión del cambio", "María del Carmen Rojas"));
    }

    [Theory]
    [InlineData("contacto maria@correo.cl", "correo")]
    [InlineData("portafolio https://mi-sitio.cl", "enlace")]
    [InlineData("ver www.linkedin.com/in/x", "enlace")]
    [InlineData("RUN 12.345.678-5", "RUN")]
    [InlineData("12345678-K", "RUN")]
    [InlineData("llamar +56 9 1234 5678", "teléfono")]
    [InlineData("fono 912345678", "teléfono")]
    [InlineData("(2) 2345-6789 9", "teléfono")]
    public void Datos_de_contacto_se_detectan(string texto, string motivoEsperado)
    {
        var motivo = DetectorPii.Detectar(texto, Nombre);

        Assert.NotNull(motivo);
        Assert.Contains(motivoEsperado, motivo);
    }

    [Theory]
    [InlineData("Excel por Maria")]     // sin tilde
    [InlineData("PÉREZ consultores")]   // mayúsculas y tilde
    [InlineData("Proyectos de soto.")]  // con puntuación
    public void Nombre_del_vecino_se_detecta_sin_importar_tildes_ni_mayusculas(string texto)
    {
        Assert.Equal("contiene tu nombre", DetectorPii.Detectar(texto, Nombre));
    }

    [Fact]
    public void Sin_nombre_no_se_revisa_el_nombre()
    {
        Assert.Null(DetectorPii.Detectar("Pérez consultores"));
    }
}
