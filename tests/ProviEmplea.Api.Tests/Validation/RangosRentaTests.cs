using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Validation;

/// <summary>La renta máxima se traduce al último rango de vw_cv_ciego que comienza en o bajo ese monto.</summary>
public class RangosRentaTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(499_999, 1)]
    [InlineData(500_000, 2)]
    [InlineData(700_000, 2)]
    [InlineData(800_000, 3)]
    [InlineData(1_199_999, 3)]
    [InlineData(1_200_000, 4)]
    [InlineData(1_800_000, 5)]
    [InlineData(10_000_000, 5)]
    public void Renta_maxima_se_traduce_al_rango_correcto(int renta, int rangoEsperado)
    {
        Assert.Equal(rangoEsperado, RangosRenta.RangoMaximoPara(renta));
    }
}
