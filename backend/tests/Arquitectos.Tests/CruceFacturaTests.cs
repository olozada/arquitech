using Arquitectos.Application.Compras;
using Arquitectos.Domain.Entidades;

namespace Arquitectos.Tests;

public class CruceFacturaTests
{
    [Fact]
    public void PrecioExacto_QuedaConciliada()
    {
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 1000, 2, 0)],
            [new LineaFacturaCruce(0, 10, 1, 2, 1000)],
            2000, 0, 2000, 0, 0, 100);

        Assert.Equal(EstadoConciliacionFactura.Conciliada, resultado.Estado);
        Assert.Equal(ResultadoCruceLinea.Ok, resultado.Lineas[0].Resultado);
    }

    [Fact]
    public void UnPesoDeDiferencia_ConToleranciaCero_QuedaConDiferencias()
    {
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 1000, 1, 0)],
            [new LineaFacturaCruce(0, 10, 1, 1, 1001)],
            1001, 0, 1001, 0, 0, 100);

        Assert.Equal(ResultadoCruceLinea.DiferenciaPrecio, resultado.Lineas[0].Resultado);
        Assert.Equal(EstadoConciliacionFactura.ConDiferencias, resultado.Estado);
    }

    [Fact]
    public void DiferenciaDentroDelUnoPorCiento_QuedaOk()
    {
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 1000, 1, 0)],
            [new LineaFacturaCruce(0, 10, 1, 1, 1005)],
            1005, 0, 1005, 1, 0, 100);

        Assert.Equal(ResultadoCruceLinea.Ok, resultado.Lineas[0].Resultado);
        Assert.Equal(EstadoConciliacionFactura.Conciliada, resultado.Estado);
    }

    [Fact]
    public void FacturadoMayorQueRecibido_MarcaFacturadoSinRecibir()
    {
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 100, 1, 0)],
            [new LineaFacturaCruce(0, 10, 1, 2, 100)],
            200, 0, 200, 0, 0, 100);

        Assert.Equal(ResultadoCruceLinea.FacturadoSinRecibir, resultado.Lineas[0].Resultado);
        Assert.Equal(1, resultado.Lineas[0].DiferenciaCantidad);
    }

    [Fact]
    public void InsumoSinOrden_MarcaNoPedido()
    {
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 100, 1, 0)],
            [new LineaFacturaCruce(0, 99, null, 1, 100)],
            100, 0, 100, 0, 0, 100);

        Assert.Equal(ResultadoCruceLinea.NoPedido, resultado.Lineas[0].Resultado);
    }

    [Fact]
    public void DosFacturas_ConsumenElSaldoDeLaMismaLinea()
    {
        var oc = new[] { new LineaOcCruce(1, 10, 100, 5, 3) };
        var resultado = CruceFactura.Cruzar(
            oc,
            [new LineaFacturaCruce(0, 10, 1, 2, 100)],
            200, 0, 200, 0, 0, 100);

        Assert.Equal(ResultadoCruceLinea.Ok, resultado.Lineas[0].Resultado);

        var segunda = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 100, 5, 5)],
            [new LineaFacturaCruce(0, 10, 1, 1, 100)],
            100, 0, 100, 0, 0, 100);

        Assert.Equal(ResultadoCruceLinea.FacturadoSinRecibir, segunda.Lineas[0].Resultado);
    }

    [Fact]
    public void VariasOrdenes_SeCruzanPorLinea()
    {
        var resultado = CruceFactura.Cruzar(
            [
                new LineaOcCruce(1, 10, 100, 1, 0),
                new LineaOcCruce(2, 11, 200, 1, 0)
            ],
            [
                new LineaFacturaCruce(0, 10, 1, 1, 100),
                new LineaFacturaCruce(1, 11, 2, 1, 200)
            ],
            300, 0, 300, 0, 0, 100);

        Assert.Equal(EstadoConciliacionFactura.Conciliada, resultado.Estado);
        Assert.Equal(2, resultado.Lineas.Count);
    }

    [Fact]
    public void TotalQueNoCuadra_QuedaConDiferencias()
    {
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 100, 1, 0)],
            [new LineaFacturaCruce(0, 10, 1, 1, 100)],
            100, 19, 300, 0, 0, 100);

        Assert.False(resultado.TotalCuadra);
        Assert.Equal(EstadoConciliacionFactura.ConDiferencias, resultado.Estado);
    }

    [Fact]
    public void Cruce_con_valores_netos_de_nota_credito()
    {
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 100, 10, 0)],
            [new LineaFacturaCruce(0, 10, 1, 8, 100)],
            800, 0, 800, 0, 0, 100);

        Assert.Equal(EstadoConciliacionFactura.Conciliada, resultado.Estado);
        Assert.Equal(ResultadoCruceLinea.Ok, resultado.Lineas[0].Resultado);
    }

    [Fact]
    public void RedondeoDentroDeTolerancia_Cuadra()
    {
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 10.3333m, 3, 0)],
            [new LineaFacturaCruce(0, 10, 1, 3, 10.3333m)],
            31, 0, 31, 0, 0, 1);

        Assert.True(resultado.TotalCuadra);
    }

    [Fact]
    public void Diferencia_de_cuarenta_centavos_con_un_peso_tolerado_QuedaOk()
    {
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 1000, 1, 0)],
            [new LineaFacturaCruce(0, 10, 1, 1, 1000.40m)],
            1000.40m, 0, 1000.40m, 0, 1, 100);

        Assert.Equal(ResultadoCruceLinea.Ok, resultado.Lineas[0].Resultado);
        Assert.Equal(EstadoConciliacionFactura.Conciliada, resultado.Estado);
    }

    [Fact]
    public void Diferencia_de_cinco_pesos_con_tolerancia_de_uno_MarcaDiferenciaPrecio()
    {
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 1000, 1, 0)],
            [new LineaFacturaCruce(0, 10, 1, 1, 1005)],
            1005, 0, 1005, 0, 1, 100);

        Assert.Equal(ResultadoCruceLinea.DiferenciaPrecio, resultado.Lineas[0].Resultado);
    }

    [Fact]
    public void UnPorCiento_sobre_mil_supera_tolerancia_absoluta_de_cinco()
    {
        var limite = Math.Max(1000m * 1m / 100m, 5m);
        Assert.Equal(10m, limite);
        var resultado = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 1000, 1, 0)],
            [new LineaFacturaCruce(0, 10, 1, 1, 1008)],
            1008, 0, 1008, 1, 5, 100);

        Assert.Equal(ResultadoCruceLinea.Ok, resultado.Lineas[0].Resultado);
    }

    [Fact]
    public void Cero_por_ciento_y_cero_valor_se_comporta_como_antes()
    {
        var uno = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 1000, 1, 0)],
            [new LineaFacturaCruce(0, 10, 1, 1, 1001)],
            1001, 0, 1001, 0, 0, 100);

        Assert.Equal(ResultadoCruceLinea.DiferenciaPrecio, uno.Lineas[0].Resultado);

        var dentroPct = CruceFactura.Cruzar(
            [new LineaOcCruce(1, 10, 1000, 1, 0)],
            [new LineaFacturaCruce(0, 10, 1, 1, 1005)],
            1005, 0, 1005, 1, 0, 100);

        Assert.Equal(ResultadoCruceLinea.Ok, dentroPct.Lineas[0].Resultado);
    }

    [Fact]
    public void RecepcionParcial_DejaLaOrdenParcial()
    {
        var estado = EstadoRecepcionOrden.EstadoPorRecepcion([(10, 4)]);
        Assert.Equal(EstadoOrdenCompra.RecibidaParcial, estado);
    }

    [Fact]
    public void RecepcionTotal_DejaLaOrdenRecibida()
    {
        var estado = EstadoRecepcionOrden.EstadoPorRecepcion([(10, 10), (2, 3)]);
        Assert.Equal(EstadoOrdenCompra.Recibida, estado);
    }
}
