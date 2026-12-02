using ProviEmplea.Models;

namespace ProviEmplea.Api.Tests.Validation;

/// <summary>
/// Matriz de etapas de una solicitud de talento (PB_16, RF_08).
/// Entrada: estado actual y estado pedido. Acción: consultar la matriz.
/// Resultado: si la OMIL puede registrar ese cambio.
/// </summary>
public class TransicionesSolicitudTalentoTests
{
    [Theory]
    [InlineData("Pendiente OMIL", "Cerrada")]
    [InlineData("Autorizada", "Entrevista")]
    [InlineData("Autorizada", "Contratado")]
    [InlineData("Autorizada", "No seleccionado")]
    [InlineData("Autorizada", "Cerrada")]
    [InlineData("Entrevista", "Contratado")]
    [InlineData("Entrevista", "No seleccionado")]
    [InlineData("Entrevista", "Cerrada")]
    public void Transicion_valida_se_acepta(string desde, string hacia) =>
        Assert.True(TransicionesSolicitudTalento.EsValida(desde, hacia));

    [Theory]
    [InlineData("Pendiente OMIL", "Autorizada")]     // solo por /autorizar
    [InlineData("Pendiente OMIL", "Entrevista")]
    [InlineData("Pendiente OMIL", "Contratado")]
    [InlineData("Pendiente OMIL", "No seleccionado")]
    [InlineData("Entrevista", "Autorizada")]          // no hay vuelta atrás
    [InlineData("Entrevista", "Entrevista")]
    [InlineData("Autorizada", "Pendiente OMIL")]
    [InlineData("Contratado", "Cerrada")]
    [InlineData("Contratado", "Entrevista")]
    [InlineData("No seleccionado", "Contratado")]
    [InlineData("Cerrada", "Autorizada")]
    [InlineData("Desconocido", "Cerrada")]
    [InlineData("Autorizada", "Desconocido")]
    public void Transicion_invalida_se_rechaza(string desde, string hacia) =>
        Assert.False(TransicionesSolicitudTalento.EsValida(desde, hacia));

    [Fact]
    public void Estados_finales_son_contratado_no_seleccionado_y_cerrada()
    {
        Assert.Equal(["Contratado", "No seleccionado", "Cerrada"], EstadosSolicitudTalento.Finales);
        Assert.All(EstadosSolicitudTalento.Finales, e => Assert.True(TransicionesSolicitudTalento.EsFinal(e)));
        Assert.All(EstadosSolicitudTalento.Activos, e => Assert.False(TransicionesSolicitudTalento.EsFinal(e)));
        Assert.Equal(6, EstadosSolicitudTalento.Todos.Count);
    }

    [Theory]
    [InlineData("Cerrada", true)]
    [InlineData("No seleccionado", true)]
    [InlineData("Contratado", false)]
    [InlineData("Entrevista", false)]
    public void Motivo_requerido_solo_al_cerrar_o_no_seleccionar(string estado, bool requiere) =>
        Assert.Equal(requiere, TransicionesSolicitudTalento.RequiereMotivo(estado));
}
