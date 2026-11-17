using ProviEmplea.Validation;

namespace ProviEmplea.Api.Tests.Validation;

public class RunChilenoTests
{
    [Theory]
    [InlineData("12.345.678-5", "12345678-5")]
    [InlineData("12345678-5", "12345678-5")]
    [InlineData("123456785", "12345678-5")]
    [InlineData("  12.345.678-5  ", "12345678-5")]
    [InlineData("11.111.111-1", "11111111-1")]
    [InlineData("1.111.111-4", "1111111-4")]      // cuerpo de 7 dígitos
    [InlineData("10.000.013-K", "10000013-K")]    // DV = K
    [InlineData("10.000.013-k", "10000013-K")]    // k minúscula se normaliza
    [InlineData("10.000.004-0", "10000004-0")]    // DV = 0
    public void Normalizar_RunValido_DevuelveFormatoCanonico(string entrada, string esperado)
    {
        Assert.Equal(esperado, RunChileno.Normalizar(entrada));
    }

    [Theory]
    [InlineData("12.345.678-K")]   // DV incorrecto
    [InlineData("12.345.678-4")]   // DV incorrecto
    [InlineData("1234567A-5")]     // letra en el cuerpo
    [InlineData("01.234.567-8")]   // cero a la izquierda
    [InlineData("1-9")]            // demasiado corto
    [InlineData("123.456.789-01")] // demasiado largo
    [InlineData("12.345.678-X")]   // DV no permitido
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Normalizar_RunInvalido_DevuelveNull(string? entrada)
    {
        Assert.Null(RunChileno.Normalizar(entrada));
    }

    [Fact]
    public void RunAttribute_AceptaNull_ParaQueRequiredDecida()
    {
        Assert.True(new RunAttribute().IsValid(null));
    }

    [Theory]
    [InlineData("12.345.678-5", true)]
    [InlineData("12.345.678-K", false)]
    public void RunAttribute_ValidaDigitoVerificador(string run, bool esperado)
    {
        Assert.Equal(esperado, new RunAttribute().IsValid(run));
    }
}
