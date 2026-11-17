using ProviEmplea.Validation;

namespace ProviEmplea.Api.Tests.Validation;

public class CorreoCorporativoTests
{
    [Theory]
    [InlineData("rrhh@andes.cl")]
    [InlineData("Contacto@Empresa.COM")]
    [InlineData("seleccion@providencia.cl")]
    [InlineData("rrhh@sub.empresa.cl")]
    public void Correo_de_dominio_propio_es_corporativo(string email)
    {
        Assert.True(CorreoCorporativo.EsCorporativo(email));
    }

    [Theory]
    [InlineData("empresa@gmail.com")]
    [InlineData("empresa@GMAIL.COM")]
    [InlineData("empresa@hotmail.cl")]
    [InlineData("empresa@outlook.com")]
    [InlineData("empresa@yahoo.es")]
    [InlineData("empresa@icloud.com")]
    [InlineData("empresa@proton.me")]
    [InlineData("empresa@mail.gmail.com")]   // subdominio de un proveedor gratuito
    [InlineData("sin-arroba.cl")]
    [InlineData("@andes.cl")]
    [InlineData("rrhh@localhost")]
    [InlineData("")]
    [InlineData(null)]
    public void Correo_gratuito_o_mal_formado_no_es_corporativo(string? email)
    {
        Assert.False(CorreoCorporativo.EsCorporativo(email));
    }

    [Theory]
    [InlineData("RRHH@Andes.CL", "andes.cl")]
    [InlineData("  a@b.cl ", "b.cl")]
    [InlineData("sin-arroba", null)]
    public void Dominio_se_normaliza_a_minusculas(string email, string? esperado)
    {
        Assert.Equal(esperado, CorreoCorporativo.Dominio(email));
    }

    [Theory]
    [InlineData("76.123.456-0", true)]
    [InlineData("77.654.321-7", true)]
    [InlineData("76.123.456-1", false)]
    public void RutEmpresa_valida_digito_verificador(string rut, bool esperado)
    {
        Assert.Equal(esperado, new RutEmpresaAttribute().IsValid(rut));
    }
}
