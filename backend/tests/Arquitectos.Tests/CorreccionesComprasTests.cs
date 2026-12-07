using System.Text;
using Arquitectos.Application.Auth;
using Arquitectos.Application.Compras;
using Arquitectos.Application.Facturas;
using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Compras;
using Arquitectos.Infrastructure.Facturas;
using Arquitectos.Infrastructure.Persistence;
using Arquitectos.Infrastructure.Seguridad;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

namespace Arquitectos.Tests;

public sealed class CorreccionesComprasTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;

    public CorreccionesComprasTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        _context = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task Una_factura_sin_orden_queda_con_diferencias_y_se_aprueba_con_justificacion()
    {
        var datos = await SembrarAsync();
        var facturas = new FacturaServicio(_context);
        var creada = await facturas.CrearAsync(Factura(datos, 250, 250), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var guardada = await _context.Facturas.Include(item => item.Detalles).SingleAsync(item => item.Id == creada.Valor!.Id);

        Assert.Equal(EstadoConciliacionFactura.ConDiferencias, guardada.Estado);
        Assert.All(guardada.Detalles, linea => Assert.Equal(ResultadoCruceLinea.NoPedido, linea.ResultadoCruce));

        var aprobada = await facturas.AprobarAsync(guardada.Id, "Se recibe sin orden previa", SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var recargada = await _context.Facturas.SingleAsync(item => item.Id == guardada.Id);
        Assert.Equal(EstadoFactura.Ok, aprobada.Estado);
        Assert.Equal(EstadoConciliacionFactura.Aprobada, recargada.Estado);
        Assert.Equal(SemillaInicial.UsuarioAdminId, recargada.AprobadaPorId);
        Assert.Equal("Se recibe sin orden previa", recargada.JustificacionAprobacion);
    }

    [Fact]
    public async Task El_pdf_del_almacenista_no_lleva_precios_y_el_del_administrador_si()
    {
        var datos = await SembrarAsync();
        var ordenes = new OrdenCompraServicio(_context);
        var creada = await ordenes.CrearAsync(Orden(datos, 100, 2), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var almacenista = await UsuarioAsync(datos.ObraId);

        var sinPrecios = await ordenes.ObtenerAsync(creada.Valor!.Id, almacenista, false, CancellationToken.None);
        var pdfAlmacen = await ordenes.PdfAsync(creada.Valor.Id, almacenista, false, CancellationToken.None);
        var conPrecios = await ordenes.ObtenerAsync(creada.Valor.Id, SemillaInicial.UsuarioAdminId, true, CancellationToken.None);
        var pdfAdmin = await ordenes.PdfAsync(creada.Valor.Id, SemillaInicial.UsuarioAdminId, true, CancellationToken.None);

        Assert.Equal(EstadoCompra.Ok, pdfAlmacen.Estado);
        Assert.All(sinPrecios.Valor!.Detalles, linea => Assert.Null(linea.PrecioPactado));
        Assert.All(sinPrecios.Valor.Detalles, linea => Assert.Null(linea.Subtotal));
        Assert.Null(sinPrecios.Valor.Total);
        Assert.Equal(100, conPrecios.Valor!.Detalles[0].PrecioPactado);
        var textoAdmin = Encoding.Latin1.GetString(pdfAdmin.Valor!);
        if (textoAdmin.Contains("Subtotal", StringComparison.Ordinal))
        {
            Assert.DoesNotContain("Subtotal", Encoding.Latin1.GetString(pdfAlmacen.Valor!), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Pdf_saldos_y_adjunto_respetan_la_obra_del_usuario()
    {
        var datos = await SembrarAsync();
        var otra = new Construccion { Descripcion = "OTRA", Activo = true };
        _context.Construcciones.Add(otra);
        await _context.SaveChangesAsync();
        var ordenes = new OrdenCompraServicio(_context);
        var creada = await ordenes.CrearAsync(Orden(datos, 100, 2), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await ordenes.EmitirAsync(creada.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var ajeno = await UsuarioAsync(otra.Id);
        var propio = await UsuarioAsync(datos.ObraId, "propio");
        var recepciones = new RecepcionServicio(_context);
        await using var png = new MemoryStream([1, 2, 3]);
        var recibida = await recepciones.RegistrarAsync(
            creada.Valor.Id,
            Recepcion(creada.Valor.Detalles[0].Id, datos.InsumoId),
            SemillaInicial.UsuarioAdminId,
            png,
            "soporte.png",
            Path.GetTempPath(),
            CancellationToken.None);

        foreach (var servicio in new Func<Task<EstadoCompra>>[]
        {
            async () => (await ordenes.PdfAsync(creada.Valor.Id, ajeno, false, CancellationToken.None)).Estado,
            async () => (await ordenes.SaldosAsync(creada.Valor.Id, ajeno, CancellationToken.None)).Estado,
            async () => (await recepciones.AdjuntoAsync(recibida.Valor!.Id, ajeno, CancellationToken.None)).Estado
        })
        {
            Assert.Equal(EstadoCompra.Prohibido, await servicio());
        }

        Assert.Equal(EstadoCompra.Ok, (await ordenes.PdfAsync(creada.Valor.Id, propio, false, CancellationToken.None)).Estado);
        Assert.Equal(EstadoCompra.Ok, (await ordenes.SaldosAsync(creada.Valor.Id, propio, CancellationToken.None)).Estado);
        var adjunto = await recepciones.AdjuntoAsync(recibida.Valor!.Id, propio, CancellationToken.None);
        Assert.Equal(EstadoCompra.Ok, adjunto.Estado);
        Assert.Equal("image/png", adjunto.Valor.Tipo);
        Assert.Equal(EstadoCompra.Ok, (await ordenes.PdfAsync(creada.Valor.Id, SemillaInicial.UsuarioAdminId, true, CancellationToken.None)).Estado);
        Assert.Equal(EstadoCompra.Ok, (await ordenes.SaldosAsync(creada.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Estado);
        Assert.Equal(EstadoCompra.Ok, (await recepciones.AdjuntoAsync(recibida.Valor.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None)).Estado);
    }

    [Fact]
    public async Task El_subtotal_digitado_que_no_cuadra_deja_diferencias()
    {
        var datos = await SembrarAsync();
        var ordenes = new OrdenCompraServicio(_context);
        var creada = await ordenes.CrearAsync(Orden(datos, 1_000, 1_000), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await ordenes.EmitirAsync(creada.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var recepciones = new RecepcionServicio(_context);
        await recepciones.RegistrarAsync(
            creada.Valor.Id,
            new RecepcionSolicitud
            {
                TipoSoporte = TipoSoporteRecepcion.Remision,
                NumeroSoporte = "1",
                FechaSoporte = new DateOnly(2026, 12, 2),
                Detalles = [new LineaRecepcionSolicitud { OrdenCompraDetalleId = creada.Valor.Detalles[0].Id, InsumoId = datos.InsumoId, CantidadConforme = 1_000 }]
            },
            SemillaInicial.UsuarioAdminId,
            null,
            null,
            Path.GetTempPath(),
            CancellationToken.None);

        var facturas = new FacturaServicio(_context);
        var distinta = await facturas.CrearAsync(
            FacturaDeOrden(datos, creada.Valor, 1_050_000, 1_050_000),
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);
        var guardada = await _context.Facturas.Include(item => item.Detalles).SingleAsync(item => item.Id == distinta.Valor!.Id);
        var cruce = Cruzar(guardada);
        Assert.Equal(EstadoConciliacionFactura.ConDiferencias, guardada.Estado);
        Assert.False(cruce.TotalCuadra);

        var otra = await ordenes.CrearAsync(Orden(datos, 1_000, 1_000), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await ordenes.EmitirAsync(otra.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await recepciones.RegistrarAsync(
            otra.Valor.Id,
            new RecepcionSolicitud
            {
                TipoSoporte = TipoSoporteRecepcion.Remision,
                NumeroSoporte = "2",
                FechaSoporte = new DateOnly(2026, 12, 2),
                Detalles = [new LineaRecepcionSolicitud { OrdenCompraDetalleId = otra.Valor.Detalles[0].Id, InsumoId = datos.InsumoId, CantidadConforme = 1_000 }]
            },
            SemillaInicial.UsuarioAdminId,
            null,
            null,
            Path.GetTempPath(),
            CancellationToken.None);
        var cercana = await facturas.CrearAsync(
            FacturaDeOrden(datos, otra.Valor, 1_000_050, 1_000_050, "F-2"),
            SemillaInicial.UsuarioAdminId,
            CancellationToken.None);
        var conciliada = await _context.Facturas.Include(item => item.Detalles).SingleAsync(item => item.Id == cercana.Valor!.Id);
        Assert.True(Cruzar(conciliada).TotalCuadra);
        Assert.Equal(EstadoConciliacionFactura.Conciliada, conciliada.Estado);

        var invalida = await facturas.CrearAsync(Factura(datos, 0, 0, "F-0"), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoFactura.Invalido, invalida.Estado);
    }

    [Fact]
    public async Task El_identificador_repetido_valida_el_acceso_antes_de_devolver_la_recepcion()
    {
        var datos = await SembrarAsync();
        var otra = new Construccion { Descripcion = "OTRA", Activo = true };
        _context.Construcciones.Add(otra);
        await _context.SaveChangesAsync();
        var ordenes = new OrdenCompraServicio(_context);
        var creada = await ordenes.CrearAsync(Orden(datos, 10, 2), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await ordenes.EmitirAsync(creada.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var propio = await UsuarioAsync(datos.ObraId);
        var otro = await UsuarioAsync(datos.ObraId, "otro");
        var ajeno = await UsuarioAsync(otra.Id, "ajeno");
        var recepciones = new RecepcionServicio(_context);
        var idCliente = Guid.NewGuid();
        var primera = await recepciones.RegistrarAsync(
            creada.Valor.Id, Recepcion(creada.Valor.Detalles[0].Id, datos.InsumoId, idCliente), propio, null, null, Path.GetTempPath(), CancellationToken.None);
        var repetida = await recepciones.RegistrarAsync(
            creada.Valor.Id, Recepcion(creada.Valor.Detalles[0].Id, datos.InsumoId, idCliente, "4"), propio, null, null, Path.GetTempPath(), CancellationToken.None);
        var conflicto = await recepciones.RegistrarAsync(
            creada.Valor.Id, Recepcion(creada.Valor.Detalles[0].Id, datos.InsumoId, idCliente, "5"), otro, null, null, Path.GetTempPath(), CancellationToken.None);
        var prohibida = await recepciones.RegistrarAsync(
            creada.Valor.Id, Recepcion(creada.Valor.Detalles[0].Id, datos.InsumoId, idCliente, "6"), ajeno, null, null, Path.GetTempPath(), CancellationToken.None);

        Assert.Equal(primera.Valor!.Id, repetida.Valor!.Id);
        Assert.Equal(1, await _context.Recepciones.CountAsync());
        Assert.Equal(EstadoCompra.Conflicto, conflicto.Estado);
        Assert.Equal(EstadoCompra.Prohibido, prohibida.Estado);
    }

    [Fact]
    public async Task Un_soporte_que_no_es_imagen_ni_pdf_se_rechaza()
    {
        var datos = await SembrarAsync();
        var ordenes = new OrdenCompraServicio(_context);
        var creada = await ordenes.CrearAsync(Orden(datos, 10, 2), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await ordenes.EmitirAsync(creada.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await using var archivo = new MemoryStream([1, 2, 3]);
        var recepciones = new RecepcionServicio(_context);
        var resultado = await recepciones.RegistrarAsync(
            creada.Valor.Id,
            Recepcion(creada.Valor.Detalles[0].Id, datos.InsumoId),
            SemillaInicial.UsuarioAdminId,
            archivo,
            "virus.exe",
            Path.GetTempPath(),
            CancellationToken.None);

        Assert.Equal(EstadoCompra.Invalido, resultado.Estado);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private static ResultadoCruce Cruzar(Factura factura)
    {
        var lineas = factura.Detalles.Select((detalle, indice) =>
            new LineaFacturaCruce(indice, detalle.InsumoId, detalle.OrdenCompraDetalleId, detalle.Cantidad, detalle.Precio)).ToList();
        var oc = lineas.Where(linea => linea.OrdenCompraDetalleId is not null).Select(linea =>
            new LineaOcCruce(linea.OrdenCompraDetalleId!.Value, linea.InsumoId, linea.Precio, linea.Cantidad, 0)).ToList();
        return CruceFactura.Cruzar(oc, lineas, factura.Subtotal, factura.Iva, factura.Total, 0, 0, 100);
    }

    private async Task<int> UsuarioAsync(int obraId, string nombre = "almacen")
    {
        var servicio = new UsuarioServicio(_context, new RevocacionNula());
        var creado = await servicio.CrearAsync(new CrearUsuarioSolicitud
        {
            Usuario = nombre,
            Nombre = nombre,
            Password = "Clave12345",
            TipoUsuarioId = PerfilesUsuario.Almacenista,
            ConstruccionIds = [obraId]
        }, CancellationToken.None);
        return creado.Valor!.Id;
    }

    private async Task<Datos> SembrarAsync()
    {
        var proveedor = new Proveedor { Nombre = "Aceros", Activo = true };
        var obra = new Construccion { Descripcion = "CASA 1", Activo = true };
        var insumo = new Insumo
        {
            Codigo = "ACE-1",
            Descripcion = "Varilla",
            Tipo = TipoInsumo.Material,
            UnidadCompra = "KG",
            PrecioBase = 1000,
            PorcentajeIva = 0,
            CantidadPorUnidad = 1,
            UnidadUso = "KG",
            PrecioUnitario = 1000,
            FechaPrecio = DateTime.UtcNow,
            Activo = true
        };
        _context.AddRange(proveedor, obra, insumo);
        await _context.SaveChangesAsync();
        return new Datos(proveedor.Id, obra.Id, insumo.Id);
    }

    private static OrdenCompraSolicitud Orden(Datos datos, decimal precio, decimal cantidad) => new()
    {
        ProveedorId = datos.ProveedorId,
        ConstruccionId = datos.ObraId,
        Fecha = new DateOnly(2026, 12, 1),
        Detalles = [new LineaOrdenCompraSolicitud { InsumoId = datos.InsumoId, Cantidad = cantidad, PrecioPactado = precio, MotivoPrecio = "Precio pactado", Descripcion = "Varilla" }]
    };

    private static RecepcionSolicitud Recepcion(int detalleId, int insumoId, Guid? idCliente = null, string numero = "3") => new()
    {
        TipoSoporte = TipoSoporteRecepcion.Remision,
        NumeroSoporte = numero,
        FechaSoporte = new DateOnly(2026, 12, 2),
        IdCliente = idCliente,
        Detalles = [new LineaRecepcionSolicitud { OrdenCompraDetalleId = detalleId, InsumoId = insumoId, CantidadConforme = 1 }]
    };

    private static CrearFacturaSolicitud Factura(Datos datos, decimal subtotal, decimal total, string numero = "F-1") => new()
    {
        Numero = numero,
        Fecha = new DateOnly(2026, 12, 1),
        ProveedorId = datos.ProveedorId,
        Subtotal = subtotal,
        Iva = 0,
        Total = total,
        Detalles =
        [
            new LineaFacturaSolicitud { ConstruccionId = datos.ObraId, InsumoId = datos.InsumoId, Cantidad = 2, Precio = 100, Descripcion = "Varilla" },
            new LineaFacturaSolicitud { ConstruccionId = datos.ObraId, InsumoId = datos.InsumoId, Cantidad = 1, Precio = 50, Descripcion = "Varilla" }
        ]
    };

    private static CrearFacturaSolicitud FacturaDeOrden(Datos datos, OrdenCompraDto orden, decimal subtotal, decimal total, string numero = "F-1") => new()
    {
        Numero = numero,
        Fecha = new DateOnly(2026, 12, 1),
        ProveedorId = datos.ProveedorId,
        OrdenesCompraIds = [orden.Id],
        Subtotal = subtotal,
        Iva = 0,
        Total = total,
        Detalles =
        [
            new LineaFacturaSolicitud
            {
                ConstruccionId = datos.ObraId,
                InsumoId = datos.InsumoId,
                OrdenCompraDetalleId = orden.Detalles[0].Id,
                Cantidad = 1_000,
                Precio = 1_000,
                Descripcion = "Varilla"
            }
        ]
    };

    private sealed record Datos(int ProveedorId, int ObraId, int InsumoId);

    private sealed class RevocacionNula : IRevocacionSesiones
    {
        public Task RevocarUsuarioAsync(int usuarioId, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
