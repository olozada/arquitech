using Arquitectos.Application.Compras;
using Arquitectos.Application.Facturas;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Compras;
using Arquitectos.Infrastructure.Facturas;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Tests;

public sealed class NotaCreditoServicioTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly FacturaServicio _facturas;
    private readonly NotaCreditoServicio _notas;
    private readonly OrdenCompraServicio _ordenes;

    public NotaCreditoServicioTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        _context = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options);
        _context.Database.EnsureCreated();
        _facturas = new FacturaServicio(_context);
        _notas = new NotaCreditoServicio(_context, _facturas);
        _ordenes = new OrdenCompraServicio(_context);
    }

    [Fact]
    public async Task Rechazar_marca_soporte_pendiente()
    {
        var id = await FacturaRechazadaAsync();
        var factura = await _context.Facturas.SingleAsync(item => item.Id == id);
        Assert.Equal(SoporteRechazo.Pendiente, factura.SoporteRechazo);
    }

    [Fact]
    public async Task Nota_total_cierra_soporte_y_libera_saldo_de_oc()
    {
        var escenario = await EscenarioOcFacturadaRechazadaAsync(cantidad: 10, precio: 100);
        var detalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == escenario.FacturaId);
        var saldosAntes = await _ordenes.SaldosAsync(escenario.OrdenId, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(0, saldosAntes.Valor!.Single().PorFacturar);

        var nota = await _notas.RegistrarAsync(escenario.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-1",
            Fecha = new DateOnly(2026, 12, 5),
            Subtotal = 1000,
            Iva = 0,
            Total = 1000,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 10, Valor = 1000 }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoFactura.Ok, nota.Estado);
        var factura = await _context.Facturas.SingleAsync(item => item.Id == escenario.FacturaId);
        Assert.Equal(SoporteRechazo.NotaCreditoTotal, factura.SoporteRechazo);
        var saldos = await _ordenes.SaldosAsync(escenario.OrdenId, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(10, saldos.Valor!.Single().PorFacturar);
    }

    [Fact]
    public async Task Nota_parcial_re_cruce_guarda_tolerancia_valor_vigente()
    {
        var param = await _context.ParametrosCompras.SingleAsync(item => item.Clave == LecturaParametrosCompras.ToleranciaPrecioValor);
        param.Valor = 2;
        await _context.SaveChangesAsync();
        var escenario = await EscenarioOcFacturadaRechazadaAsync(cantidad: 10, precio: 100, precioOc: 100);
        var detalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == escenario.FacturaId);
        await _notas.RegistrarAsync(escenario.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-TOL",
            Fecha = new DateOnly(2026, 12, 5),
            Subtotal = 200,
            Iva = 0,
            Total = 200,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 2, Valor = 200 }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var factura = await _context.Facturas.SingleAsync(item => item.Id == escenario.FacturaId);
        Assert.Equal(2m, factura.ToleranciaAplicadaValor);
    }

    [Fact]
    public async Task Nota_parcial_re_cruza_a_conciliada()
    {
        var escenario = await EscenarioOcFacturadaRechazadaAsync(cantidad: 10, precio: 100, precioOc: 100);
        var detalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == escenario.FacturaId);
        var nota = await _notas.RegistrarAsync(escenario.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-P1",
            Fecha = new DateOnly(2026, 12, 5),
            Subtotal = 200,
            Iva = 0,
            Total = 200,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 2, Valor = 200 }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoFactura.Ok, nota.Estado);
        var factura = await _context.Facturas.SingleAsync(item => item.Id == escenario.FacturaId);
        Assert.Equal(EstadoConciliacionFactura.Conciliada, factura.Estado);
        Assert.Null(factura.SoporteRechazo);
    }

    [Fact]
    public async Task Nota_parcial_re_cruza_a_con_diferencias()
    {
        var escenario = await EscenarioOcFacturadaRechazadaAsync(cantidad: 10, precio: 150, precioOc: 100);
        var detalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == escenario.FacturaId);
        detalle.DiferenciaPrecio = 50;
        detalle.ResultadoCruce = ResultadoCruceLinea.DiferenciaPrecio;
        await _context.SaveChangesAsync();

        var nota = await _notas.RegistrarAsync(escenario.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-P2",
            Fecha = new DateOnly(2026, 12, 5),
            Subtotal = 100,
            Iva = 0,
            Total = 100,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 1, Valor = 150 }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoFactura.Ok, nota.Estado);
        var factura = await _context.Facturas.SingleAsync(item => item.Id == escenario.FacturaId);
        Assert.Equal(EstadoConciliacionFactura.ConDiferencias, factura.Estado);
    }

    [Fact]
    public async Task Registrar_nota_no_cambia_quien_registro_la_factura()
    {
        var escenario = await EscenarioOcFacturadaRechazadaAsync();
        var original = await _context.Facturas.Where(item => item.Id == escenario.FacturaId)
            .Select(item => item.UsuarioRegistroId)
            .SingleAsync();
        var otro = await OtroAdministradorAsync("nota-registro");
        var detalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == escenario.FacturaId);
        await _notas.RegistrarAsync(escenario.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-REG",
            Fecha = new DateOnly(2026, 12, 5),
            Subtotal = 100,
            Iva = 0,
            Total = 100,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 1, Valor = 100 }]
        }, otro, CancellationToken.None);

        Assert.Equal(original, await _context.Facturas.Where(item => item.Id == escenario.FacturaId)
            .Select(item => item.UsuarioRegistroId)
            .SingleAsync());
    }

    [Fact]
    public async Task Aprobar_QuienRegistroLaNota_Rechaza()
    {
        await OtroAdministradorAsync("segundo");
        var escenario = await EscenarioOcFacturadaRechazadaAsync(cantidad: 10, precio: 600_000, precioOc: 100);
        var detalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == escenario.FacturaId);
        var quienNota = await OtroAdministradorAsync("quien-nota");
        await _notas.RegistrarAsync(escenario.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-SEG",
            Fecha = new DateOnly(2026, 12, 5),
            Subtotal = 100_000,
            Iva = 0,
            Total = 100_000,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 1, Valor = 100_000 }]
        }, quienNota, CancellationToken.None);

        var rechazo = await _facturas.AprobarAsync(
            escenario.FacturaId, "Se acepta la diferencia", quienNota, CancellationToken.None);
        Assert.Equal(EstadoFactura.Invalido, rechazo.Estado);
        Assert.Equal(DiferenciaAprobacionFactura.MensajeMismoResponsable, rechazo.Mensaje);
    }

    [Fact]
    public async Task Nota_total_sobre_aprobada_marca_anulada()
    {
        await OtroAdministradorAsync("segundo");
        var escenario = await EscenarioOcFacturadaRechazadaAsync(cantidad: 10, precio: 100, precioOc: 100);
        var aprobador = await OtroAdministradorAsync("aprobador");
        var entidad = await _context.Facturas.SingleAsync(item => item.Id == escenario.FacturaId);
        entidad.Estado = EstadoConciliacionFactura.ConDiferencias;
        await _context.SaveChangesAsync();
        await _facturas.AprobarAsync(escenario.FacturaId, "Se acepta la diferencia", aprobador, CancellationToken.None);
        var detalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == escenario.FacturaId);
        await _notas.RegistrarAsync(escenario.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-TOT-APR",
            Fecha = new DateOnly(2026, 12, 6),
            Subtotal = 1000,
            Iva = 0,
            Total = 1000,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 10, Valor = 1000 }]
        }, aprobador, CancellationToken.None);

        var vista = await _facturas.ObtenerAsync(escenario.FacturaId, CancellationToken.None, aprobador);
        Assert.True(vista.Valor!.NotaCreditoTotalSobreAprobada);
        Assert.Equal(EstadoConciliacionFactura.Aprobada.ToString(), vista.Valor.Estado);
    }

    [Fact]
    public async Task Nota_que_supera_lo_facturado_es_invalida()
    {
        var escenario = await EscenarioOcFacturadaRechazadaAsync();
        var detalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == escenario.FacturaId);
        var nota = await _notas.RegistrarAsync(escenario.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-X",
            Fecha = new DateOnly(2026, 12, 5),
            Subtotal = 5000,
            Iva = 0,
            Total = 5000,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 99, Valor = 5000 }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoFactura.Invalido, nota.Estado);
    }

    [Fact]
    public async Task Numero_y_cufe_duplicados_son_conflicto()
    {
        var datos = await SembrarAsync();
        var escenario = await EscenarioOcFacturadaRechazadaAsync(datos: datos);
        var detalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == escenario.FacturaId);
        var baseNota = new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-DUP",
            Fecha = new DateOnly(2026, 12, 5),
            Cufe = "CUFE-NC-1",
            Subtotal = 100,
            Iva = 0,
            Total = 100,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 1, Valor = 100 }]
        };
        Assert.Equal(EstadoFactura.Ok, (await _notas.RegistrarAsync(escenario.FacturaId, baseNota, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Estado);

        var otra = await EscenarioOcFacturadaRechazadaAsync(datos: datos, numeroFactura: "F-2");
        var otroDetalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == otra.FacturaId);
        var numeroRepetido = await _notas.RegistrarAsync(otra.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-DUP",
            Fecha = new DateOnly(2026, 12, 6),
            Subtotal = 100,
            Iva = 0,
            Total = 100,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = otroDetalle.Id, Cantidad = 1, Valor = 100 }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoFactura.Conflicto, numeroRepetido.Estado);

        var cufeRepetido = await _notas.RegistrarAsync(otra.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-DUP-2",
            Fecha = new DateOnly(2026, 12, 6),
            Cufe = "CUFE-NC-1",
            Subtotal = 100,
            Iva = 0,
            Total = 100,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = otroDetalle.Id, Cantidad = 1, Valor = 100 }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoFactura.Conflicto, cufeRepetido.Estado);
    }

    [Fact]
    public async Task Reemplazo_marca_factura_y_cruza_la_nueva()
    {
        var escenario = await EscenarioOcFacturadaRechazadaAsync();
        var orden = await _context.OrdenesCompra.SingleAsync(item => item.Id == escenario.OrdenId);
        var nueva = await _facturas.CrearAsync(new CrearFacturaSolicitud
        {
            Numero = "F-NUEVA",
            Fecha = new DateOnly(2026, 12, 6),
            ProveedorId = orden.ProveedorId,
            OrdenesCompraIds = [orden.Id],
            Subtotal = 1000,
            Iva = 0,
            Total = 1000,
            Detalles =
            [
                new LineaFacturaSolicitud
                {
                    ConstruccionId = orden.ConstruccionId,
                    InsumoId = escenario.InsumoId,
                    OrdenCompraDetalleId = escenario.DetalleOcId,
                    Cantidad = 10,
                    Precio = 100,
                    Descripcion = "Varilla"
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var resultado = await _notas.ReemplazarAsync(
            escenario.FacturaId, nueva.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var vieja = await _context.Facturas.SingleAsync(item => item.Id == escenario.FacturaId);
        Assert.Equal(EstadoFactura.Ok, resultado.Estado);
        Assert.Equal(SoporteRechazo.Reemplazada, vieja.SoporteRechazo);
        Assert.Equal(nueva.Valor.Id, vieja.ReemplazadaPorFacturaId);
        Assert.NotEqual(EstadoConciliacionFactura.PendienteCruce, (await _context.Facturas.SingleAsync(item => item.Id == nueva.Valor.Id)).Estado);
    }

    [Fact]
    public async Task Saldos_de_oc_descuentan_nota_parcial()
    {
        var escenario = await EscenarioOcFacturadaRechazadaAsync(cantidad: 10, precio: 100, precioOc: 100);
        var detalle = await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == escenario.FacturaId);
        await _notas.RegistrarAsync(escenario.FacturaId, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-SALDO",
            Fecha = new DateOnly(2026, 12, 5),
            Subtotal = 300,
            Iva = 0,
            Total = 300,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 3, Valor = 300 }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var saldos = await _ordenes.SaldosAsync(escenario.OrdenId, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(3, saldos.Valor!.Single().PorFacturar);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private async Task<int> FacturaRechazadaAsync()
    {
        var escenario = await EscenarioOcFacturadaRechazadaAsync();
        return escenario.FacturaId;
    }

    private async Task<Escenario> EscenarioOcFacturadaRechazadaAsync(
        decimal cantidad = 10,
        decimal precio = 100,
        decimal precioOc = 100,
        string numeroFactura = "F-OC-1",
        DatosSemilla? datos = null)
    {
        datos ??= await SembrarAsync();
        var creada = await _ordenes.CrearAsync(new OrdenCompraSolicitud
        {
            ProveedorId = datos.ProveedorId,
            ConstruccionId = datos.ObraId,
            Fecha = new DateOnly(2026, 12, 1),
            Detalles =
            [
                new LineaOrdenCompraSolicitud
                {
                    InsumoId = datos.InsumoId,
                    Cantidad = cantidad,
                    PrecioPactado = precioOc,
                    MotivoPrecio = "Precio pactado",
                    Descripcion = "Varilla"
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await _ordenes.EmitirAsync(creada.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var ordenDto = creada.Valor;
        var recepciones = new RecepcionServicio(_context);
        await recepciones.RegistrarAsync(
            ordenDto.Id,
            new RecepcionSolicitud
            {
                TipoSoporte = TipoSoporteRecepcion.Remision,
                NumeroSoporte = "R-1",
                FechaSoporte = new DateOnly(2026, 12, 2),
                Detalles =
                [
                    new LineaRecepcionSolicitud
                    {
                        OrdenCompraDetalleId = ordenDto.Detalles[0].Id,
                        InsumoId = datos.InsumoId,
                        CantidadConforme = cantidad
                    }
                ]
            },
            SemillaInicial.UsuarioAdminId,
            null,
            null,
            Path.GetTempPath(),
            CancellationToken.None);
        var total = cantidad * precio;
        var factura = await _facturas.CrearAsync(new CrearFacturaSolicitud
        {
            Numero = numeroFactura,
            Fecha = new DateOnly(2026, 12, 3),
            ProveedorId = datos.ProveedorId,
            OrdenesCompraIds = [ordenDto.Id],
            Subtotal = total,
            Iva = 0,
            Total = total,
            Detalles =
            [
                new LineaFacturaSolicitud
                {
                    ConstruccionId = datos.ObraId,
                    InsumoId = datos.InsumoId,
                    OrdenCompraDetalleId = ordenDto.Detalles[0].Id,
                    Cantidad = cantidad,
                    Precio = precio,
                    Descripcion = "Varilla"
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var entidad = await _context.Facturas.SingleAsync(item => item.Id == factura.Valor!.Id);
        if (entidad.Estado != EstadoConciliacionFactura.ConDiferencias)
        {
            entidad.Estado = EstadoConciliacionFactura.ConDiferencias;
            await _context.SaveChangesAsync();
        }

        await _facturas.RechazarAsync(entidad.Id, "No corresponde", SemillaInicial.UsuarioAdminId, CancellationToken.None);
        return new Escenario(
            ordenDto.Id,
            ordenDto.Detalles[0].Id,
            factura.Valor!.Id,
            datos.InsumoId);
    }

    private int _marca;

    private async Task<DatosSemilla> SembrarAsync()
    {
        var marca = Interlocked.Increment(ref _marca);
        var proveedor = new Proveedor { Nombre = $"Aceros NC {marca}", Activo = true };
        var obra = new Construccion { Descripcion = $"CASA NC {marca}", Activo = true };
        var insumo = new Insumo
        {
            Codigo = $"NC-{marca}",
            Descripcion = "Varilla",
            Tipo = TipoInsumo.Material,
            UnidadCompra = "UND",
            PrecioBase = 100,
            PorcentajeIva = 0,
            CantidadPorUnidad = 1,
            UnidadUso = "UND",
            PrecioUnitario = 100,
            FechaPrecio = DateTime.UtcNow,
            Activo = true
        };
        _context.AddRange(proveedor, obra, insumo);
        await _context.SaveChangesAsync();
        return new DatosSemilla(proveedor.Id, obra.Id, insumo.Id);
    }

    private async Task<int> OtroAdministradorAsync(string usuario)
    {
        var existente = await _context.Usuarios.SingleOrDefaultAsync(item => item.NombreUsuario == usuario);
        if (existente is not null)
        {
            return existente.Id;
        }

        var entidad = new Usuario
        {
            NombreUsuario = usuario,
            Nombre = usuario,
            PasswordHash = "hash",
            TipoUsuarioId = SemillaInicial.TipoAdministradorId,
            Activo = true
        };
        _context.Usuarios.Add(entidad);
        await _context.SaveChangesAsync();
        return entidad.Id;
    }

    private sealed record DatosSemilla(int ProveedorId, int ObraId, int InsumoId);

    private sealed record Escenario(int OrdenId, int DetalleOcId, int FacturaId, int InsumoId);
}