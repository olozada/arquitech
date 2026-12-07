using System.ComponentModel.DataAnnotations;
using Arquitectos.Application.Dashboard;

namespace Arquitectos.Tests;

public sealed class ReglasAlertasComprasTests
{
    private static readonly DateOnly Hoy = new(2026, 6, 15);
    private static readonly OpcionesDashboard Opciones = new();

    [Fact]
    public void A11_dispara_con_FechaEntrega_vencida_y_no_en_el_borde()
    {
        var oc = new OcEmitidaSinRecepcion(1, 10, 1, "Obra", "Prov", 100_000m, Hoy.AddDays(-8), null);
        var ocOk = new OcEmitidaSinRecepcion(2, 11, 1, "Obra", "Prov", 50_000m, Hoy.AddDays(-7), null);

        var alertas = ReglasAlertasCompras.OcEmitidaSinRecepcion([oc, ocOk], Hoy, Opciones);

        var alerta = Assert.Single(alertas);
        Assert.Equal("A11", alerta.Tipo);
        Assert.Equal("Media", alerta.Severidad);
        Assert.Equal(1, alerta.OrdenCompraId);
        Assert.Contains("100.000", alerta.Detalle);
    }

    [Fact]
    public void A11_sin_FechaEntrega_usa_EmitidaEn_mas_dias_configurados()
    {
        var emitida = Hoy.AddDays(-(Opciones.DiasEntregaSinFecha + Opciones.DiasOcSinRecepcion + 1));
        var oc = new OcEmitidaSinRecepcion(3, 12, 1, "Obra", "Prov", 20_000m, null, emitida);

        var alerta = Assert.Single(ReglasAlertasCompras.OcEmitidaSinRecepcion([oc], Hoy, Opciones));

        Assert.Equal("Media", alerta.Severidad);
    }

    [Fact]
    public void A11_es_alta_cuando_supera_el_doble_de_dias_configurados()
    {
        var emitida = Hoy.AddDays(-(Opciones.DiasEntregaSinFecha + Opciones.DiasOcSinRecepcion * 2 + 1));
        var oc = new OcEmitidaSinRecepcion(5, 14, 1, "Obra", "Prov", 20_000m, null, emitida);

        var alerta = Assert.Single(ReglasAlertasCompras.OcEmitidaSinRecepcion([oc], Hoy, Opciones));

        Assert.Equal("Alta", alerta.Severidad);
    }

    [Fact]
    public void A11_no_dispara_sin_referencia_de_entrega()
    {
        var oc = new OcEmitidaSinRecepcion(4, 13, 1, "Obra", "Prov", 10_000m, null, null);
        Assert.Empty(ReglasAlertasCompras.OcEmitidaSinRecepcion([oc], Hoy, Opciones));
    }

    [Fact]
    public void A12_dispara_y_respeta_borde_de_dias()
    {
        var dispara = Linea(30, Hoy.AddDays(-31));
        var borde = Linea(31, Hoy.AddDays(-30));

        var alertas = ReglasAlertasCompras.RecibidoSinFacturar([dispara, borde], Hoy, Opciones);

        var alerta = Assert.Single(alertas);
        Assert.Equal("A12", alerta.Tipo);
        Assert.Equal(30, alerta.OrdenCompraId);
        Assert.Equal(200m, alerta.Impacto);
        Assert.Contains("15/05/2026", alerta.Detalle);
        Assert.Contains("1 línea pendiente", alerta.Detalle);
    }

    [Fact]
    public void A12_agrupa_varias_lineas_de_la_misma_oc()
    {
        var fecha = Hoy.AddDays(-40);
        var lineas = new[]
        {
            new LineaRecibidoSinFacturar(30, 30, 1, "Obra", 1, "Cemento", 2m, 100m, fecha),
            new LineaRecibidoSinFacturar(30, 30, 1, "Obra", 2, "Arena", 1m, 50m, fecha.AddDays(-5)),
        };

        var alerta = Assert.Single(ReglasAlertasCompras.RecibidoSinFacturar(lineas, Hoy, Opciones));

        Assert.Equal(30, alerta.OrdenCompraId);
        Assert.Equal(250m, alerta.Impacto);
        Assert.Contains("2 líneas pendientes", alerta.Detalle);
        Assert.Contains("01/05/2026", alerta.Detalle);
    }

    [Fact]
    public void A13_ConDiferencias_y_RechazadaPendiente_en_borde()
    {
        var diferencias = Factura(1, false, Hoy.AddDays(-6), 50_000m);
        var borde = Factura(2, false, Hoy.AddDays(-5), 10_000m);
        var rechazada = Factura(3, true, Hoy.AddDays(-8), 80_000m);

        var alertas = ReglasAlertasCompras.FacturaSinDecidir([diferencias, borde, rechazada], Hoy, Opciones);

        Assert.Equal(2, alertas.Count);
        Assert.All(alertas, alerta => Assert.Equal("A13", alerta.Tipo));
        Assert.Contains(alertas, alerta => alerta.FacturaId == 1 && alerta.Detalle.Contains("diferencias"));
        Assert.Contains(alertas, alerta => alerta.FacturaId == 3 && alerta.Detalle.Contains("nota crédito"));
    }

    [Fact]
    public void A14_parcial_detenida_dispara_tras_el_umbral()
    {
        var oc = new OcParcialDetenida(5, 20, 1, "Obra", Hoy.AddDays(-16), 300m);
        var borde = new OcParcialDetenida(6, 21, 1, "Obra", Hoy.AddDays(-15), 100m);

        var alerta = Assert.Single(ReglasAlertasCompras.ParcialDetenida([oc, borde], Hoy, Opciones));

        Assert.Equal("A14", alerta.Tipo);
        Assert.Equal(5, alerta.OrdenCompraId);
        Assert.Contains("30/05/2026", alerta.Detalle);
    }

    [Fact]
    public void A15_ignora_reposicion_y_usa_borde()
    {
        var sinRepos = LineaRechazo(Hoy.AddDays(-11), tieneReposicion: false);
        var conRepos = LineaRechazo(Hoy.AddDays(-20), tieneReposicion: true);
        var borde = LineaRechazo(Hoy.AddDays(-10), tieneReposicion: false);

        var alerta = Assert.Single(ReglasAlertasCompras.RechazoSinReposicion([sinRepos, conRepos, borde], Hoy, Opciones));

        Assert.Equal("A15", alerta.Tipo);
        Assert.Equal("Baja", alerta.Severidad);
    }

    [Fact]
    public void OpcionesDashboard_rechaza_dias_compras_fuera_de_rango()
    {
        var opciones = new OpcionesDashboard { DiasOcSinRecepcion = 0 };
        var resultados = new List<ValidationResult>();
        var valida = Validator.TryValidateObject(opciones, new ValidationContext(opciones), resultados, validateAllProperties: true);

        Assert.False(valida);
        Assert.Contains(resultados, item => item.MemberNames.Contains(nameof(OpcionesDashboard.DiasOcSinRecepcion)));
    }

    private static LineaRecibidoSinFacturar Linea(int ocId, DateOnly fechaSoporte) =>
        new(ocId, ocId, 1, "Obra", ocId, "Cemento", 2m, 100m, fechaSoporte);

    private static FacturaPendienteDecision Factura(int id, bool rechazada, DateOnly fecha, decimal impacto) =>
        new(id, rechazada ? "F-R" : "F-D", 1, "Obra", rechazada, fecha, impacto);

    private static LineaRechazoSinReposicion LineaRechazo(DateOnly fecha, bool tieneReposicion) =>
        new(7, 30, 1, "Obra", "Varilla", 2m, 150m, fecha, tieneReposicion);
}