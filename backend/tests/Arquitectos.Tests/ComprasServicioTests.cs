using Arquitectos.Application.Actas;
using Arquitectos.Application.Compras;
using Arquitectos.Application.Facturas;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Auditoria;
using Arquitectos.Infrastructure.Compras;
using Arquitectos.Infrastructure.Facturas;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using QuestPDF.Infrastructure;

namespace Arquitectos.Tests;

public sealed class OrdenCompraServicioTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly OrdenCompraServicio _servicio;

    public OrdenCompraServicioTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        _context = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options);
        _context.Database.EnsureCreated();
        _servicio = new OrdenCompraServicio(_context);
    }

    [Fact]
    public async Task No_se_edita_una_orden_emitida()
    {
        var datos = await SembrarAsync();
        var creada = await _servicio.CrearAsync(Solicitud(datos, 100), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await _servicio.EmitirAsync(creada.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var editada = await _servicio.ActualizarAsync(creada.Valor.Id, Solicitud(datos, 90), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoCompra.Invalido, editada.Estado);
    }

    [Fact]
    public async Task El_motivo_es_obligatorio_si_cambia_el_precio()
    {
        var datos = await SembrarAsync();
        var solicitud = Solicitud(datos, 90);
        solicitud.Detalles[0].MotivoPrecio = null;
        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoCompra.Invalido, creada.Estado);
    }

    [Fact]
    public async Task Anular_con_recepciones_falla_y_el_estado_sigue_la_cantidad()
    {
        var datos = await SembrarAsync();
        var creada = await _servicio.CrearAsync(Solicitud(datos, 100), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await _servicio.EmitirAsync(creada.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var recepciones = new RecepcionServicio(_context);
        var parcial = await recepciones.RegistrarAsync(
            creada.Valor.Id,
            Recepcion(creada.Valor.Detalles[0].Id, datos.InsumoId, 4, 0),
            SemillaInicial.UsuarioAdminId,
            null,
            null,
            Path.GetTempPath(),
            CancellationToken.None);
        Assert.Equal(EstadoCompra.Ok, parcial.Estado);
        Assert.Equal(EstadoOrdenCompra.RecibidaParcial, await EstadoAsync(creada.Valor.Id));

        var anulada = await _servicio.AnularAsync(creada.Valor.Id, "Ya no llega", CancellationToken.None);
        Assert.Equal(EstadoCompra.Invalido, anulada.Estado);

        await recepciones.RegistrarAsync(
            creada.Valor.Id,
            Recepcion(creada.Valor.Detalles[0].Id, datos.InsumoId, 6, 0),
            SemillaInicial.UsuarioAdminId,
            null,
            null,
            Path.GetTempPath(),
            CancellationToken.None);
        Assert.Equal(EstadoOrdenCompra.Recibida, await EstadoAsync(creada.Valor.Id));
    }

    [Fact]
    public async Task El_pdf_tiene_contenido()
    {
        var datos = await SembrarAsync();
        var creada = await _servicio.CrearAsync(Solicitud(datos, 100), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var pdf = await _servicio.PdfAsync(creada.Valor!.Id, SemillaInicial.UsuarioAdminId, true, CancellationToken.None);
        Assert.True(pdf.Valor!.Length > 100);
    }

    [Fact]
    public async Task Emitir_LineaSinItemEnObraConPresupuesto_Falla()
    {
        var datos = await SembrarAsync();
        await PresupuestoAprobadoAsync(datos.ObraId);
        var creada = await _servicio.CrearAsync(Solicitud(datos, 100), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var emitida = await _servicio.EmitirAsync(creada.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoCompra.Invalido, emitida.Estado);
        Assert.Contains("Línea Varilla", emitida.Mensaje);
        Assert.Contains(CrearActaValidador.MensajeItemPresupuestoRequerido, emitida.Mensaje);
        Assert.Equal(EstadoOrdenCompra.Borrador, await EstadoAsync(creada.Valor.Id));

        var corta = Solicitud(datos, 100);
        corta.Detalles[0].NoPresupuestado = true;
        corta.Detalles[0].MotivoNoPresupuestado = "corto";
        var conMarca = await _servicio.CrearAsync(corta, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var rechazada = await _servicio.EmitirAsync(conMarca.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Contains(CrearActaValidador.MensajeMotivoNoPresupuestado, rechazada.Mensaje);
    }

    [Fact]
    public async Task BorradorSinItem_SeGuarda()
    {
        var datos = await SembrarAsync();
        await PresupuestoAprobadoAsync(datos.ObraId);
        var creada = await _servicio.CrearAsync(Solicitud(datos, 100), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoCompra.Ok, creada.Estado);
        Assert.Equal(EstadoOrdenCompra.Borrador, await EstadoAsync(creada.Valor!.Id));
        Assert.False(creada.Valor.Detalles[0].NoPresupuestado);
        Assert.Null(creada.Valor.Detalles[0].MotivoNoPresupuestado);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private async Task<EstadoOrdenCompra> EstadoAsync(int id) =>
        await _context.OrdenesCompra.Where(item => item.Id == id).Select(item => item.Estado).SingleAsync();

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
            PrecioBase = 100,
            PorcentajeIva = 0,
            CantidadPorUnidad = 1,
            UnidadUso = "KG",
            PrecioUnitario = 100,
            FechaPrecio = DateTime.UtcNow,
            Activo = true
        };
        _context.AddRange(proveedor, obra, insumo);
        await _context.SaveChangesAsync();
        _context.ProveedorMateriales.Add(new ProveedorMaterial
        {
            ProveedorId = proveedor.Id,
            InsumoId = insumo.Id,
            Precio = 100,
            Activo = true
        });
        await _context.SaveChangesAsync();
        return new Datos(proveedor.Id, obra.Id, insumo.Id);
    }

    private async Task PresupuestoAprobadoAsync(int obraId)
    {
        _context.Presupuestos.Add(new Presupuesto
        {
            ConstruccionId = obraId,
            Nombre = "Aprobado",
            Estado = EstadoPresupuesto.Aprobado,
            Fecha = new DateOnly(2026, 3, 1)
        });
        await _context.SaveChangesAsync();
    }

    private static OrdenCompraSolicitud Solicitud(Datos datos, decimal precio) =>
        new()
        {
            ProveedorId = datos.ProveedorId,
            ConstruccionId = datos.ObraId,
            Fecha = new DateOnly(2026, 12, 1),
            Detalles =
            [
                new LineaOrdenCompraSolicitud
                {
                    InsumoId = datos.InsumoId,
                    Cantidad = 10,
                    PrecioPactado = precio,
                    MotivoPrecio = precio == 100 ? null : "Descuento pactado",
                    Descripcion = "Varilla"
                }
            ]
        };

    private static RecepcionSolicitud Recepcion(int detalleId, int insumoId, decimal conforme, decimal rechazada) =>
        new()
        {
            TipoSoporte = TipoSoporteRecepcion.Remision,
            NumeroSoporte = "R-1",
            FechaSoporte = new DateOnly(2026, 12, 2),
            IdCliente = Guid.NewGuid(),
            Detalles =
            [
                new LineaRecepcionSolicitud
                {
                    OrdenCompraDetalleId = detalleId,
                    InsumoId = insumoId,
                    CantidadConforme = conforme,
                    CantidadRechazada = rechazada,
                    MotivoRechazo = rechazada > 0 ? MotivoRechazoRecepcion.Dano : MotivoRechazoRecepcion.Ninguno
                }
            ]
        };

    private sealed record Datos(int ProveedorId, int ObraId, int InsumoId);
}

public sealed class RecepcionServicioTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;

    public RecepcionServicioTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        _context = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task Obra_no_permitida_queda_prohibida_y_el_rechazo_exige_motivo()
    {
        var ordenes = new OrdenCompraServicio(_context);
        var proveedor = new Proveedor { Nombre = "Aceros", Activo = true };
        var obra = new Construccion { Descripcion = "CASA 9", Activo = true };
        var insumo = new Insumo
        {
            Codigo = "ACE-9",
            Descripcion = "Varilla",
            Tipo = TipoInsumo.Material,
            UnidadCompra = "KG",
            PrecioBase = 10,
            PorcentajeIva = 0,
            CantidadPorUnidad = 1,
            UnidadUso = "KG",
            PrecioUnitario = 10,
            FechaPrecio = DateTime.UtcNow,
            Activo = true
        };
        _context.AddRange(proveedor, obra, insumo);
        await _context.SaveChangesAsync();
        _context.ProveedorMateriales.Add(new ProveedorMaterial
        {
            ProveedorId = proveedor.Id,
            InsumoId = insumo.Id,
            Precio = 10,
            Activo = true
        });
        await _context.SaveChangesAsync();
        var almacenista = new Usuario
        {
            NombreUsuario = "almacen",
            Nombre = "Almacén",
            PasswordHash = "x",
            TipoUsuarioId = 5,
            Activo = true
        };
        _context.Usuarios.Add(almacenista);
        await _context.SaveChangesAsync();
        var creada = await ordenes.CrearAsync(new OrdenCompraSolicitud
        {
            ProveedorId = proveedor.Id,
            ConstruccionId = obra.Id,
            Fecha = new DateOnly(2026, 12, 1),
            Detalles = [new LineaOrdenCompraSolicitud { InsumoId = insumo.Id, Cantidad = 2, PrecioPactado = 10, Descripcion = "Varilla" }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await ordenes.EmitirAsync(creada.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var servicio = new RecepcionServicio(_context);
        var prohibida = await servicio.RegistrarAsync(
            creada.Valor.Id,
            new RecepcionSolicitud
            {
                TipoSoporte = TipoSoporteRecepcion.Remision,
                NumeroSoporte = "1",
                FechaSoporte = new DateOnly(2026, 12, 2),
                Detalles = [new LineaRecepcionSolicitud { OrdenCompraDetalleId = creada.Valor.Detalles[0].Id, InsumoId = insumo.Id, CantidadConforme = 1 }]
            },
            almacenista.Id,
            null,
            null,
            Path.GetTempPath(),
            CancellationToken.None);
        Assert.Equal(EstadoCompra.Prohibido, prohibida.Estado);

        _context.UsuarioConstrucciones.Add(new UsuarioConstruccion { UsuarioId = almacenista.Id, ConstruccionId = obra.Id });
        await _context.SaveChangesAsync();
        var sinMotivo = await servicio.RegistrarAsync(
            creada.Valor.Id,
            new RecepcionSolicitud
            {
                TipoSoporte = TipoSoporteRecepcion.Remision,
                NumeroSoporte = "2",
                FechaSoporte = new DateOnly(2026, 12, 2),
                Detalles =
                [
                    new LineaRecepcionSolicitud
                    {
                        OrdenCompraDetalleId = creada.Valor.Detalles[0].Id,
                        InsumoId = insumo.Id,
                        CantidadRechazada = 1,
                        MotivoRechazo = MotivoRechazoRecepcion.Ninguno
                    }
                ]
            },
            almacenista.Id,
            null,
            null,
            Path.GetTempPath(),
            CancellationToken.None);
        Assert.Equal(EstadoCompra.Invalido, sinMotivo.Estado);

        var idCliente = Guid.NewGuid();
        var primera = await servicio.RegistrarAsync(creada.Valor.Id, new RecepcionSolicitud
        {
            TipoSoporte = TipoSoporteRecepcion.Remision,
            NumeroSoporte = "3",
            FechaSoporte = new DateOnly(2026, 12, 2),
            IdCliente = idCliente,
            Detalles = [new LineaRecepcionSolicitud { OrdenCompraDetalleId = creada.Valor.Detalles[0].Id, InsumoId = insumo.Id, CantidadConforme = 1 }]
        }, almacenista.Id, null, null, Path.GetTempPath(), CancellationToken.None);
        var repetida = await servicio.RegistrarAsync(creada.Valor.Id, new RecepcionSolicitud
        {
            TipoSoporte = TipoSoporteRecepcion.Remision,
            NumeroSoporte = "4",
            FechaSoporte = new DateOnly(2026, 12, 2),
            IdCliente = idCliente,
            Detalles = [new LineaRecepcionSolicitud { OrdenCompraDetalleId = creada.Valor.Detalles[0].Id, InsumoId = insumo.Id, CantidadConforme = 1 }]
        }, almacenista.Id, null, null, Path.GetTempPath(), CancellationToken.None);
        Assert.Equal(primera.Valor!.Id, repetida.Valor!.Id);
        Assert.Equal(1, await _context.Recepciones.CountAsync());

        var vista = await ordenes.ObtenerAsync(creada.Valor.Id, almacenista.Id, false, CancellationToken.None);
        Assert.All(vista.Valor!.Detalles, linea => Assert.Null(linea.PrecioPactado));
        Assert.Null(vista.Valor.Total);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }
}

public sealed class ParametroComprasTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly ParametroComprasServicio _servicio;

    public ParametroComprasTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>()
            .UseSqlite(_conexion)
            .AddInterceptors(new AuditoriaInterceptor(new HttpContextAccessor()))
            .Options;
        _context = new ArquitectosDbContext(opciones);
        _context.Database.EnsureCreated();
        _servicio = new ParametroComprasServicio(_context, new MemoryCache(new MemoryCacheOptions()));
    }

    [Fact]
    public async Task El_rango_se_valida_y_el_cambio_queda_auditado()
    {
        var lista = await _servicio.ListarAsync(CancellationToken.None);
        var fila = lista.Single(item => item.Clave == "ToleranciaPrecioLinea");
        var invalido = await _servicio.GuardarAsync(fila.Clave, 150, fila.RowVersion, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoCompra.Invalido, invalido.Estado);

        var guardado = await _servicio.GuardarAsync(fila.Clave, 1, fila.RowVersion, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoCompra.Ok, guardado.Estado);
        Assert.Contains(_context.Auditorias, item => item.Entidad == nameof(ParametroCompras));
    }

    [Fact]
    public async Task El_umbral_de_aprobacion_acepta_pesos_y_rechaza_un_negativo()
    {
        var lista = await _servicio.ListarAsync(CancellationToken.None);
        var fila = lista.Single(item => item.Clave == LecturaParametrosCompras.UmbralAprobacionDiferencia);
        Assert.Equal(500_000m, fila.Valor);

        var invalido = await _servicio.GuardarAsync(fila.Clave, -1, fila.RowVersion, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoCompra.Invalido, invalido.Estado);

        var guardado = await _servicio.GuardarAsync(fila.Clave, 750_000, fila.RowVersion, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoCompra.Ok, guardado.Estado);
        Assert.Equal(750_000m, guardado.Valor!.Valor);
    }

    [Fact]
    public async Task ToleranciaPrecioValor_rechaza_valores_fuera_de_rango()
    {
        var lista = await _servicio.ListarAsync(CancellationToken.None);
        var fila = lista.Single(item => item.Clave == LecturaParametrosCompras.ToleranciaPrecioValor);

        var invalido = await _servicio.GuardarAsync(fila.Clave, 100_001, fila.RowVersion, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoCompra.Invalido, invalido.Estado);

        var guardado = await _servicio.GuardarAsync(fila.Clave, 1, fila.RowVersion, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoCompra.Ok, guardado.Estado);
    }

    [Fact]
    public async Task Una_factura_conciliada_no_cambia_al_mover_la_tolerancia()
    {
        var facturas = new FacturaServicio(_context);
        var proveedor = new Proveedor { Nombre = "Aceros", Activo = true };
        var obra = new Construccion { Descripcion = "CASA 1", Activo = true };
        var insumo = new Insumo
        {
            Codigo = "A",
            Descripcion = "A",
            Tipo = TipoInsumo.Material,
            UnidadCompra = "UND",
            PrecioBase = 1,
            PorcentajeIva = 0,
            CantidadPorUnidad = 1,
            UnidadUso = "UND",
            PrecioUnitario = 1,
            FechaPrecio = DateTime.UtcNow,
            Activo = true
        };
        _context.AddRange(proveedor, obra, insumo);
        await _context.SaveChangesAsync();
        var creada = await facturas.CrearAsync(new CrearFacturaSolicitud
        {
            Numero = "F-9",
            Fecha = new DateOnly(2026, 12, 1),
            ProveedorId = proveedor.Id,
            Subtotal = 10,
            Iva = 0,
            Total = 10,
            Detalles =
            [
                new LineaFacturaSolicitud
                {
                    ConstruccionId = obra.Id,
                    InsumoId = insumo.Id,
                    Cantidad = 1,
                    Precio = 10,
                    Descripcion = "A"
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var entidad = await _context.Facturas.SingleAsync(item => item.Id == creada.Valor!.Id);
        entidad.Estado = EstadoConciliacionFactura.Conciliada;
        await _context.SaveChangesAsync();
        var fila = (await _servicio.ListarAsync(CancellationToken.None)).Single(item => item.Clave == "ToleranciaPrecioLinea");
        await _servicio.GuardarAsync(fila.Clave, 5, fila.RowVersion, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var estado = await _context.Facturas.Where(item => item.Id == creada.Valor.Id).Select(item => item.Estado).SingleAsync();
        Assert.Equal(EstadoConciliacionFactura.Conciliada, estado);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }
}

public sealed class FacturaElectronicaServicioTests
{
    [Fact]
    public void El_nit_se_normaliza()
    {
        Assert.Equal("900123456", FacturaElectronicaServicio.NormalizarNit("900.123.456-1"));
        Assert.Equal("900123456", FacturaElectronicaServicio.NormalizarNit("900123456"));
    }

    [Fact]
    public async Task El_cufe_repetido_es_conflicto_y_el_codigo_se_guarda()
    {
        await using var conexion = new SqliteConnection("Data Source=:memory:");
        await conexion.OpenAsync();
        await using var context = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(conexion).Options);
        await context.Database.EnsureCreatedAsync();
        var proveedor = new Proveedor { Nombre = "Aceros", Nit = "900123456-1", Activo = true };
        var obra = new Construccion { Descripcion = "CASA 1", Activo = true };
        var insumo = new Insumo
        {
            Codigo = "X",
            Descripcion = "Tornillo",
            Tipo = TipoInsumo.Material,
            UnidadCompra = "UND",
            PrecioBase = 1,
            PorcentajeIva = 0,
            CantidadPorUnidad = 1,
            UnidadUso = "UND",
            PrecioUnitario = 1,
            FechaPrecio = DateTime.UtcNow,
            Activo = true
        };
        context.AddRange(proveedor, obra, insumo);
        await context.SaveChangesAsync();
        var fuente = new FuenteMemoria(
            [new FacturaElectronicaVista
            {
                Referencia = "FE-1",
                Cufe = "CUFE-1",
                NitEmisor = "900.123.456",
                Numero = "FE1",
                Fecha = new DateOnly(2026, 12, 1),
                Subtotal = 10,
                Iva = 0,
                Total = 10
            }],
            [new FacturaElectronicaDetalleVista
            {
                Referencia = "FE-1",
                Linea = 1,
                CodigoProducto = "SKU-1",
                Descripcion = "Tornillo",
                Cantidad = 1,
                PrecioUnitario = 10
            }]);
        var servicio = new FacturaElectronicaServicio(context, fuente, new FacturaServicio(context));
        var importada = await servicio.ImportarAsync("FE-1", new ImportarFacturaElectronicaSolicitud
        {
            Lineas = [new LineaImportacionSolicitud { Linea = 1, InsumoId = insumo.Id, ConstruccionId = obra.Id }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoCompra.Ok, importada.Estado);
        var oferta = await context.ProveedorMateriales.SingleAsync();
        Assert.Equal("SKU-1", oferta.CodigoProveedor);

        var repetida = await servicio.ImportarAsync("FE-1", new ImportarFacturaElectronicaSolicitud
        {
            Lineas = [new LineaImportacionSolicitud { Linea = 1, InsumoId = insumo.Id, ConstruccionId = obra.Id }]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoCompra.Conflicto, repetida.Estado);
    }

    private sealed class FuenteMemoria(
        IReadOnlyList<FacturaElectronicaVista> cabeceras,
        IReadOnlyList<FacturaElectronicaDetalleVista> detalle) : IFuenteFacturasElectronicas
    {
        public Task<IReadOnlyList<FacturaElectronicaVista>> ListarAsync(CancellationToken cancellationToken) =>
            Task.FromResult(cabeceras);

        public Task<IReadOnlyList<FacturaElectronicaDetalleVista>> DetalleAsync(string referencia, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<FacturaElectronicaDetalleVista>>(detalle.Where(item => item.Referencia == referencia).ToList());
    }
}
