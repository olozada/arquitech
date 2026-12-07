using System.Text.Json;
using Arquitectos.Application.Compras;
using Arquitectos.Application.Facturas;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Compras;
using Arquitectos.Infrastructure.Facturas;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;

namespace Arquitectos.Tests;

public sealed class FacturaServicioTests : IDisposable
{
    private readonly SqliteConnection _conexion;
    private readonly ArquitectosDbContext _context;
    private readonly FacturaServicio _servicio;

    public FacturaServicioTests()
    {
        _conexion = new SqliteConnection("Data Source=:memory:");
        _conexion.Open();
        var opciones = new DbContextOptionsBuilder<ArquitectosDbContext>()
            .UseSqlite(_conexion)
            .Options;
        _context = new ArquitectosDbContext(opciones);
        _context.Database.EnsureCreated();
        _servicio = new FacturaServicio(_context);
    }

    [Fact]
    public async Task CruzarAsync_guarda_tolerancia_aplicada_y_valor()
    {
        var catalogos = await SembrarAsync("CRU");
        var ordenes = new OrdenCompraServicio(_context);
        var orden = await ordenes.CrearAsync(new OrdenCompraSolicitud
        {
            ProveedorId = catalogos.ProveedorId,
            ConstruccionId = catalogos.ConstruccionId,
            Fecha = new DateOnly(2026, 12, 1),
            Detalles =
            [
                new LineaOrdenCompraSolicitud
                {
                    ConstruccionId = catalogos.ConstruccionId,
                    InsumoId = catalogos.CementoId,
                    Cantidad = 1,
                    PrecioPactado = 1000,
                    MotivoPrecio = "Precio pactado en obra",
                    Descripcion = "Cemento"
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoCompra.Ok, orden.Estado);
        await ordenes.EmitirAsync(orden.Valor!.Id, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var recepciones = new RecepcionServicio(_context);
        await recepciones.RegistrarAsync(
            orden.Valor.Id,
            new RecepcionSolicitud
            {
                TipoSoporte = TipoSoporteRecepcion.Remision,
                NumeroSoporte = "R-CRU",
                FechaSoporte = new DateOnly(2026, 12, 2),
                Detalles =
                [
                    new LineaRecepcionSolicitud
                    {
                        OrdenCompraDetalleId = orden.Valor.Detalles[0].Id,
                        InsumoId = catalogos.CementoId,
                        CantidadConforme = 1
                    }
                ]
            },
            SemillaInicial.UsuarioAdminId,
            null,
            null,
            string.Empty,
            CancellationToken.None);

        var parametros = new ParametroComprasServicio(_context, new MemoryCache(new MemoryCacheOptions()));
        var toleranciaValor = (await parametros.ListarAsync(CancellationToken.None))
            .Single(item => item.Clave == LecturaParametrosCompras.ToleranciaPrecioValor);
        await parametros.GuardarAsync(toleranciaValor.Clave, 1, toleranciaValor.RowVersion, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var factura = await _servicio.CrearAsync(new CrearFacturaSolicitud
        {
            Numero = "F-CRU",
            Fecha = new DateOnly(2026, 12, 3),
            ProveedorId = catalogos.ProveedorId,
            Subtotal = 1000.40m,
            Iva = 0,
            Total = 1000.40m,
            OrdenesCompraIds = [orden.Valor.Id],
            Detalles =
            [
                new LineaFacturaSolicitud
                {
                    ConstruccionId = catalogos.ConstruccionId,
                    InsumoId = catalogos.CementoId,
                    OrdenCompraDetalleId = orden.Valor.Detalles[0].Id,
                    Cantidad = 1,
                    Precio = 1000.40m,
                    Descripcion = "Cemento"
                }
            ]
        }, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoFactura.Ok, factura.Estado);
        Assert.Equal(EstadoConciliacionFactura.Conciliada.ToString(), factura.Valor!.Estado);
        Assert.Equal(0m, factura.Valor.ToleranciaAplicada);
        Assert.Equal(1m, factura.Valor.ToleranciaAplicadaValor);

        var persistida = await _context.Facturas.SingleAsync(item => item.Id == factura.Valor.Id);
        Assert.Equal(1m, persistida.ToleranciaAplicadaValor);
    }

    [Fact]
    public async Task El_total_es_la_suma_de_cantidad_por_precio()
    {
        var catalogos = await SembrarAsync();
        var creada = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var factura = await _servicio.ObtenerAsync(creada.Valor!.Id, CancellationToken.None);

        Assert.Equal(EstadoFactura.Ok, creada.Estado);
        Assert.Equal(250m, factura.Valor!.Total);
        Assert.Equal(catalogos.UnidadId, factura.Valor.Detalles[0].UnidadMedidaId);
        Assert.Equal("UND", factura.Valor.Detalles[0].UnidadMedida);
        Assert.Equal(200m, factura.Valor.Detalles[0].Subtotal);
        Assert.Equal(50m, factura.Valor.Detalles[1].Subtotal);
    }

    [Fact]
    public async Task Rechaza_el_mismo_numero_del_mismo_proveedor()
    {
        var catalogos = await SembrarAsync();
        await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var repetida = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoFactura.Invalido, repetida.Estado);
        Assert.Equal(CrearFacturaValidador.MensajeDuplicada, repetida.Mensaje);
        Assert.Equal(1, await _context.Facturas.CountAsync());
    }

    [Fact]
    public async Task Permite_el_mismo_numero_en_otro_proveedor()
    {
        var catalogos = await SembrarAsync();
        await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var otra = Solicitud(catalogos);
        otra.ProveedorId = catalogos.OtroProveedorId;
        var creada = await _servicio.CrearAsync(otra, SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoFactura.Ok, creada.Estado);
        Assert.Equal(2, await _context.Facturas.CountAsync());
    }

    [Fact]
    public async Task Eliminar_borra_la_factura_y_sus_lineas()
    {
        var catalogos = await SembrarAsync();
        var creada = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var borrada = await _servicio.EliminarAsync(creada.Valor!.Id, CancellationToken.None);

        Assert.Equal(EstadoFactura.Ok, borrada.Estado);
        Assert.Equal(0, await _context.Facturas.CountAsync());
        Assert.Equal(0, await _context.FacturaDetalles.CountAsync());
    }

    [Fact]
    public async Task El_acumulado_suma_el_mismo_insumo_de_varias_facturas()
    {
        var catalogos = await SembrarAsync();
        var primera = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await _servicio.AprobarAsync(primera.Valor!.Id, "Factura de prueba", SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var segunda = Solicitud(catalogos);
        segunda.Numero = "F-2";
        segunda.Detalles = [segunda.Detalles[0]];
        segunda.Subtotal = 200;
        segunda.Total = 200;
        var creada = await _servicio.CrearAsync(segunda, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await _servicio.AprobarAsync(creada.Valor!.Id, "Factura de prueba", SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var informe = await _servicio.ConsultarItemsAsync(
            null, null, catalogos.ProveedorId, catalogos.ConstruccionId, true, 1, 20, false, CancellationToken.None);
        var ladrillo = informe.Valor!.Items.Single(item => item.Insumo == "Ladrillo");

        Assert.Equal(4m, ladrillo.Cantidad);
        Assert.Equal(400m, ladrillo.Subtotal);
        Assert.Equal(450m, informe.Valor.Total);
    }

    [Fact]
    public async Task El_pdf_de_la_factura_tiene_contenido()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        var catalogos = await SembrarAsync();
        var creada = await _servicio.CrearAsync(Solicitud(catalogos), SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var pdf = await _servicio.PdfAsync(creada.Valor!.Id, CancellationToken.None);

        Assert.Equal(EstadoFactura.Ok, pdf.Estado);
        Assert.True(pdf.Valor!.Length > 100);
    }

    [Fact]
    public async Task La_unidad_sale_del_material_aunque_el_renglon_traiga_otra()
    {
        var catalogos = await SembrarAsync();
        var otra = new UnidadMedida { Nombre = "M2", Activo = true };
        _context.UnidadesMedida.Add(otra);
        await _context.SaveChangesAsync();
        var solicitud = Solicitud(catalogos);
        solicitud.Detalles[0].UnidadMedidaId = otra.Id;

        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var factura = await _servicio.ObtenerAsync(creada.Valor!.Id, CancellationToken.None);

        Assert.Equal(catalogos.UnidadId, factura.Valor!.Detalles[0].UnidadMedidaId);
        Assert.Equal("UND", factura.Valor.Detalles[0].UnidadMedida);
    }

    [Fact]
    public void La_diferencia_suma_precio_cantidad_y_mixta()
    {
        var precio = DiferenciaAprobacionFactura.Calcular(
            [new LineaDiferenciaAprobacion(2, 100, null, 80, ResultadoCruceLinea.DiferenciaPrecio, 180, 360)]);
        var cantidad = DiferenciaAprobacionFactura.Calcular(
            [new LineaDiferenciaAprobacion(4, null, 3, 50, ResultadoCruceLinea.FacturadoSinRecibir, 40, 160)]);
        var mixta = DiferenciaAprobacionFactura.Calcular(
        [
            new LineaDiferenciaAprobacion(2, -100, 1, 40, ResultadoCruceLinea.DiferenciaPrecio, 140, 280),
            new LineaDiferenciaAprobacion(1, 10, null, 5, ResultadoCruceLinea.DiferenciaPrecio, 15, 15)
        ]);

        Assert.Equal(200m, precio);
        Assert.Equal(150m, cantidad);
        Assert.Equal(250m, mixta);
    }

    [Fact]
    public void La_linea_no_pedida_suma_su_valor_completo()
    {
        var diferencia = DiferenciaAprobacionFactura.Calcular(
        [
            new LineaDiferenciaAprobacion(3, null, null, 0, ResultadoCruceLinea.NoPedido, 100, 300),
            new LineaDiferenciaAprobacion(1, null, null, 0, ResultadoCruceLinea.NoPedido, 40, 0)
        ]);

        Assert.Equal(340m, diferencia);
    }

    [Fact]
    public void Facturado_sin_recibir_suma_lo_no_recibido()
    {
        var conPrecioMayor = DiferenciaAprobacionFactura.Calcular(
            [new LineaDiferenciaAprobacion(5, null, 2, 50, ResultadoCruceLinea.FacturadoSinRecibir, 80, 400)]);
        var sinCantidad = DiferenciaAprobacionFactura.Calcular(
            [new LineaDiferenciaAprobacion(4, null, null, 0, ResultadoCruceLinea.FacturadoSinRecibir, 10, 40)]);

        Assert.Equal(160m, conPrecioMayor);
        Assert.Equal(40m, sinCantidad);
    }

    [Fact]
    public void Descuadre_de_totales_suma()
    {
        var lineas = new[]
        {
            new LineaDiferenciaAprobacion(1, null, null, 0, ResultadoCruceLinea.Ok, 1000, 1000)
        };

        var fuera = DiferenciaAprobacionFactura.Calcular(lineas, 1300, 190, 1600, 100);
        var dentro = DiferenciaAprobacionFactura.Calcular(lineas, 1050, 0, 1050, 100);

        Assert.Equal(410m, fuera);
        Assert.Equal(0m, dentro);
    }

    [Fact]
    public async Task Aprobar_MismoUsuarioQueRegistro_Rechaza()
    {
        var creada = await FacturaConDiferenciasAsync(segundoAdministrador: true);
        var resultado = await _servicio.AprobarAsync(creada, "Se acepta la diferencia", SemillaInicial.UsuarioAdminId, CancellationToken.None);

        Assert.Equal(EstadoFactura.Invalido, resultado.Estado);
        Assert.Equal(DiferenciaAprobacionFactura.MensajeMismoResponsable, resultado.Mensaje);
    }

    [Fact]
    public async Task Aprobar_QuienEmitioLaOC_Rechaza()
    {
        var creada = await FacturaConDiferenciasAsync(segundoAdministrador: true);
        var emisor = await OtroAdministradorAsync("emisor");
        var factura = await _context.Facturas.SingleAsync(item => item.Id == creada);
        var obra = await _context.FacturaDetalles.FirstAsync(item => item.FacturaId == creada);
        var orden = new OrdenCompra
        {
            Numero = 77,
            ProveedorId = factura.ProveedorId,
            ConstruccionId = obra.ConstruccionId,
            Fecha = new DateOnly(2026, 11, 1),
            Estado = EstadoOrdenCompra.Emitida,
            EmitidaPorId = emisor,
            FechaRegistro = DateTime.UtcNow
        };
        _context.OrdenesCompra.Add(orden);
        await _context.SaveChangesAsync();
        _context.FacturaOrdenesCompra.Add(new FacturaOrdenCompra { FacturaId = creada, OrdenCompraId = orden.Id });
        await _context.SaveChangesAsync();

        var resultado = await _servicio.AprobarAsync(creada, "Se acepta la diferencia", emisor, CancellationToken.None);

        Assert.Equal(EstadoFactura.Invalido, resultado.Estado);
        Assert.Equal(DiferenciaAprobacionFactura.MensajeMismoResponsable, resultado.Mensaje);
    }

    [Fact]
    public async Task Aprobar_SobreUmbral_SinPermiso_Rechaza()
    {
        var creada = await FacturaConDiferenciasAsync(segundoAdministrador: true, diferenciaPrecio: 300_000);
        var otro = await OtroAdministradorAsync("revisor-compras");
        var vista = await _servicio.ObtenerAsync(creada, CancellationToken.None, otro);
        var resultado = await _servicio.AprobarAsync(creada, "Se acepta la diferencia", otro, CancellationToken.None);

        Assert.False(vista.Valor!.PuedeAprobar);
        Assert.Equal(DiferenciaAprobacionFactura.MensajeSuperaUmbral(600_050, 500_000), vista.Valor.MotivoNoPuedeAprobar);
        Assert.Equal(EstadoFactura.Invalido, resultado.Estado);
        Assert.Equal(vista.Valor.MotivoNoPuedeAprobar, resultado.Mensaje);
    }

    [Fact]
    public async Task Aprobar_SobreUmbral_ConPermiso_Ok()
    {
        var creada = await FacturaConDiferenciasAsync(segundoAdministrador: true, diferenciaPrecio: 300_000);
        var otro = await OtroAdministradorAsync("aprobador", puede: true);
        var resultado = await _servicio.AprobarAsync(creada, "Se acepta la diferencia", otro, CancellationToken.None);
        var factura = await _context.Facturas.SingleAsync(item => item.Id == creada);

        Assert.Equal(EstadoFactura.Ok, resultado.Estado);
        Assert.Equal(EstadoConciliacionFactura.Aprobada, factura.Estado);
        Assert.False(factura.AprobacionSinSegregacion);
        Assert.Equal(600_050, resultado.Valor!.Diferencia);
    }

    [Fact]
    public async Task Aprobar_BajoUmbral_OtroAdmin_Ok()
    {
        var creada = await FacturaConDiferenciasAsync(segundoAdministrador: true, diferenciaPrecio: 10);
        var otro = await OtroAdministradorAsync("par");
        var vista = await _servicio.ObtenerAsync(creada, CancellationToken.None, otro);
        var resultado = await _servicio.AprobarAsync(creada, "Se acepta la diferencia", otro, CancellationToken.None);

        Assert.True(vista.Valor!.PuedeAprobar);
        Assert.Null(vista.Valor.MotivoNoPuedeAprobar);
        Assert.Equal(EstadoFactura.Ok, resultado.Estado);
        Assert.False((await _context.Facturas.SingleAsync(item => item.Id == creada)).AprobacionSinSegregacion);
    }

    [Fact]
    public async Task Aprobar_UnSoloAdministrador_MarcaSinSegregacion()
    {
        var creada = await FacturaConDiferenciasAsync(segundoAdministrador: false, diferenciaPrecio: 300_000);
        var resultado = await _servicio.AprobarAsync(creada, "Se acepta la diferencia", SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var factura = await _context.Facturas.SingleAsync(item => item.Id == creada);

        Assert.Equal(EstadoFactura.Ok, resultado.Estado);
        Assert.True(factura.AprobacionSinSegregacion);
        Assert.True(resultado.Valor!.AprobacionSinSegregacion);
        Assert.Equal("Administrador", resultado.Valor.UsuarioRegistro);
    }

    [Fact]
    public async Task Aprobar_y_Rechazar_RegistranAuditoriaConDiferencia()
    {
        var aprobada = await FacturaConDiferenciasAsync(segundoAdministrador: true, diferenciaPrecio: 10, numero: "F-AUD-1");
        var otro = await OtroAdministradorAsync("auditor");
        await _servicio.AprobarAsync(aprobada, "Se acepta la diferencia", otro, CancellationToken.None);
        var rechazada = await FacturaConDiferenciasAsync(segundoAdministrador: false, diferenciaPrecio: 25, numero: "F-AUD-2");
        await _servicio.RechazarAsync(rechazada, "No corresponde", SemillaInicial.UsuarioAdminId, CancellationToken.None);

        var registros = await _context.Auditorias.Where(item => item.Entidad == "Factura").ToListAsync();
        var aprobar = Assert.Single(registros, item => item.Accion == AccionAuditoria.Aprobar && item.EntidadId == aprobada.ToString());
        var rechazar = Assert.Single(registros, item => item.Accion == AccionAuditoria.Rechazar && item.EntidadId == rechazada.ToString());
        using var jsonAprobar = JsonDocument.Parse(aprobar.CambiosJson!);
        using var jsonRechazar = JsonDocument.Parse(rechazar.CambiosJson!);
        Assert.Equal(70, jsonAprobar.RootElement.GetProperty("diferencia").GetDecimal());
        Assert.Equal(500_000, jsonAprobar.RootElement.GetProperty("umbral").GetDecimal());
        Assert.False(jsonAprobar.RootElement.GetProperty("sinSegregacion").GetBoolean());
        Assert.Equal(100, jsonRechazar.RootElement.GetProperty("diferencia").GetDecimal());
        Assert.Equal("No corresponde", jsonRechazar.RootElement.GetProperty("justificacion").GetString());
    }

    [Fact]
    public async Task Aprobar_FacturaConLineaNoPedidaSobreUmbral_SinPermiso_Rechaza()
    {
        await OtroAdministradorAsync("segundo");
        var catalogos = await SembrarAsync("F-NP");
        var solicitud = Solicitud(catalogos);
        solicitud.Numero = "F-NP";
        solicitud.Detalles = [solicitud.Detalles[0]];
        solicitud.Detalles[0].Cantidad = 1;
        solicitud.Detalles[0].Precio = 600_000;
        solicitud.Subtotal = 600_000;
        solicitud.Iva = 0;
        solicitud.Total = 600_000;
        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var otro = await OtroAdministradorAsync("sin-permiso");
        var resultado = await _servicio.AprobarAsync(creada.Valor!.Id, "Se acepta la diferencia", otro, CancellationToken.None);

        Assert.Equal(ResultadoCruceLinea.NoPedido, (await _context.FacturaDetalles.SingleAsync(item => item.FacturaId == creada.Valor.Id)).ResultadoCruce);
        Assert.Equal(EstadoFactura.Invalido, resultado.Estado);
        Assert.Equal(DiferenciaAprobacionFactura.MensajeSuperaUmbral(600_000, 500_000), resultado.Mensaje);
    }

    [Fact]
    public async Task Aprobar_QuienRegistroLaFactura_TrasNotaDeOtro_Rechaza()
    {
        await OtroAdministradorAsync("segundo");
        var creada = await FacturaConDiferenciasAsync(segundoAdministrador: true, diferenciaPrecio: 10, numero: "F-NOTA-OTRO");
        var detalle = await _context.FacturaDetalles.FirstAsync(item => item.FacturaId == creada);
        var quienNota = await OtroAdministradorAsync("autor-nota");
        var notas = new NotaCreditoServicio(_context, _servicio);
        await notas.RegistrarAsync(creada, new RegistrarNotaCreditoSolicitud
        {
            Numero = "NC-APR",
            Fecha = new DateOnly(2026, 12, 6),
            Subtotal = 50,
            Iva = 0,
            Total = 50,
            Detalles = [new LineaNotaCreditoSolicitud { FacturaDetalleId = detalle.Id, Cantidad = 1, Valor = 50 }]
        }, quienNota, CancellationToken.None);

        var resultado = await _servicio.AprobarAsync(creada, "Se acepta la diferencia", SemillaInicial.UsuarioAdminId, CancellationToken.None);
        Assert.Equal(EstadoFactura.Invalido, resultado.Estado);
        Assert.Equal(DiferenciaAprobacionFactura.MensajeMismoResponsable, resultado.Mensaje);
    }

    [Fact]
    public async Task Rechazar_marca_soporte_pendiente()
    {
        var creada = await FacturaConDiferenciasAsync(segundoAdministrador: false, numero: "F-PEND");
        await _servicio.RechazarAsync(creada, "No corresponde", SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var factura = await _context.Facturas.SingleAsync(item => item.Id == creada);
        Assert.Equal(EstadoConciliacionFactura.Rechazada, factura.Estado);
        Assert.Equal(SoporteRechazo.Pendiente, factura.SoporteRechazo);
    }

    [Fact]
    public async Task Consultar_SinSegregacion_Filtra()
    {
        var marcada = await FacturaConDiferenciasAsync(segundoAdministrador: false, numero: "F-SEG-1");
        await _servicio.AprobarAsync(marcada, "Se acepta la diferencia", SemillaInicial.UsuarioAdminId, CancellationToken.None);
        await OtroAdministradorAsync("filtro");
        var otra = await FacturaConDiferenciasAsync(segundoAdministrador: false, numero: "F-SEG-2");
        var listado = await _servicio.ConsultarAsync(
            null, null, null, null, null, null, 1, 20, CancellationToken.None, null, true);

        Assert.Equal(EstadoFactura.Ok, listado.Estado);
        Assert.Contains(listado.Valor!.Items, item => item.Id == marcada);
        Assert.DoesNotContain(listado.Valor.Items, item => item.Id == otra);
    }

    [Fact]
    public async Task Consultar_Rechazada_Pendiente_Trae_Soporte()
    {
        var creada = await FacturaConDiferenciasAsync(segundoAdministrador: false, numero: "F-SOP");
        await _servicio.RechazarAsync(creada, "No corresponde", SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var listado = await _servicio.ConsultarAsync(
            null, null, null, null, "F-SOP", null, 1, 20, CancellationToken.None, null, null, (byte)SoporteRechazo.Pendiente);

        Assert.Equal(EstadoFactura.Ok, listado.Estado);
        var item = Assert.Single(listado.Valor!.Items);
        Assert.Equal(nameof(SoporteRechazo.Pendiente), item.SoporteRechazo);
        Assert.False(item.NotaCreditoTotalSobreAprobada);
    }

    [Fact]
    public async Task Consultar_Nota_Total_Sobre_Aprobada_Marca_Anulada()
    {
        var creada = await FacturaConDiferenciasAsync(segundoAdministrador: false, numero: "F-ANUL");
        await _servicio.AprobarAsync(creada, "Se acepta la diferencia", SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var factura = await _context.Facturas.SingleAsync(item => item.Id == creada);
        var total = factura.Total > 0 ? factura.Total : 250m;
        _context.NotasCredito.Add(new NotaCredito
        {
            FacturaId = factura.Id,
            ProveedorId = factura.ProveedorId,
            Numero = "NC-ANUL",
            Fecha = new DateOnly(2026, 12, 6),
            Origen = OrigenFactura.Manual,
            Subtotal = total,
            Iva = 0,
            Total = total,
            FechaRegistro = DateTime.UtcNow,
            UsuarioRegistroId = SemillaInicial.UsuarioAdminId,
        });
        var parcialId = await FacturaConDiferenciasAsync(segundoAdministrador: false, numero: "F-PARCIAL");
        await _servicio.AprobarAsync(parcialId, "Se acepta la diferencia", SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var parcial = await _context.Facturas.SingleAsync(item => item.Id == parcialId);
        _context.NotasCredito.Add(new NotaCredito
        {
            FacturaId = parcial.Id,
            ProveedorId = parcial.ProveedorId,
            Numero = "NC-PARCIAL",
            Fecha = new DateOnly(2026, 12, 6),
            Origen = OrigenFactura.Manual,
            Subtotal = 10,
            Iva = 0,
            Total = 10,
            FechaRegistro = DateTime.UtcNow,
            UsuarioRegistroId = SemillaInicial.UsuarioAdminId,
        });
        await _context.SaveChangesAsync();

        var listado = await _servicio.ConsultarAsync(
            null, null, null, null, "F-ANUL", null, 1, 20, CancellationToken.None);
        var item = Assert.Single(listado.Valor!.Items);
        Assert.True(item.NotaCreditoTotalSobreAprobada);

        var sinCierre = await _servicio.ConsultarAsync(
            null, null, null, null, "F-PARCIAL", null, 1, 20, CancellationToken.None);
        Assert.False(Assert.Single(sinCierre.Valor!.Items).NotaCreditoTotalSobreAprobada);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private async Task<Catalogos> SembrarAsync(string marca = "")
    {
        var proveedor = new Proveedor { Nombre = "Ladrillera" + marca, Activo = true };
        var otro = new Proveedor { Nombre = "Ferretería" + marca, Activo = true };
        var obra = new Construccion { Descripcion = "CASA 1" + marca, Activo = true };
        var unidad = new UnidadMedida { Nombre = "UND" + marca, Activo = true };
        var ladrillo = Insumo("LAD" + marca, "Ladrillo");
        var cemento = Insumo("CEM" + marca, "Cemento");
        _context.AddRange(proveedor, otro, obra, unidad, ladrillo, cemento);
        await _context.SaveChangesAsync();
        return new Catalogos(proveedor.Id, otro.Id, obra.Id, unidad.Id, ladrillo.Id, cemento.Id);
    }

    private static Insumo Insumo(string codigo, string descripcion) =>
        new()
        {
            Codigo = codigo,
            Descripcion = descripcion,
            Tipo = TipoInsumo.Material,
            UnidadCompra = "UND",
            PrecioBase = 100,
            PorcentajeIva = 0,
            CantidadPorUnidad = 1,
            UnidadUso = "UND",
            PrecioUnitario = 100,
            FechaPrecio = new DateTime(2026, 11, 1, 0, 0, 0, DateTimeKind.Utc),
            Activo = true
        };

    private static CrearFacturaSolicitud Solicitud(Catalogos catalogos) =>
        new()
        {
            Numero = "F-1",
            Fecha = new DateOnly(2026, 11, 24),
            ProveedorId = catalogos.ProveedorId,
            OrdenCompra = "OC-10",
            Observacion = "Ladrillo de la casa 1",
            Subtotal = 250,
            Iva = 0,
            Total = 250,
            Detalles =
            [
                new LineaFacturaSolicitud
                {
                    ConstruccionId = catalogos.ConstruccionId,
                    InsumoId = catalogos.LadrilloId,
                    UnidadMedidaId = catalogos.UnidadId,
                    Cantidad = 2,
                    Precio = 100,
                    Descripcion = "Ladrillo tolete"
                },
                new LineaFacturaSolicitud
                {
                    ConstruccionId = catalogos.ConstruccionId,
                    InsumoId = catalogos.CementoId,
                    UnidadMedidaId = catalogos.UnidadId,
                    Cantidad = 1,
                    Precio = 50,
                    Descripcion = "Cemento"
                }
            ]
        };

    private async Task<int> FacturaConDiferenciasAsync(
        bool segundoAdministrador,
        decimal diferenciaPrecio = 0,
        string numero = "F-DIF")
    {
        if (segundoAdministrador)
        {
            await OtroAdministradorAsync("segundo");
        }

        var catalogos = await SembrarAsync(numero);
        var solicitud = Solicitud(catalogos);
        solicitud.Numero = numero;
        var creada = await _servicio.CrearAsync(solicitud, SemillaInicial.UsuarioAdminId, CancellationToken.None);
        var detalle = await _context.FacturaDetalles.FirstAsync(item => item.FacturaId == creada.Valor!.Id && item.Cantidad == 2);
        detalle.DiferenciaPrecio = diferenciaPrecio;
        if (diferenciaPrecio != 0)
        {
            detalle.ResultadoCruce = ResultadoCruceLinea.DiferenciaPrecio;
        }

        await _context.SaveChangesAsync();
        return creada.Valor!.Id;
    }

    private async Task<int> OtroAdministradorAsync(string usuario, bool puede = false)
    {
        var existente = await _context.Usuarios.SingleOrDefaultAsync(item => item.NombreUsuario == usuario);
        if (existente is not null)
        {
            existente.PuedeAprobarCompras = puede;
            await _context.SaveChangesAsync();
            return existente.Id;
        }

        var entidad = new Usuario
        {
            NombreUsuario = usuario,
            Nombre = usuario,
            PasswordHash = "hash",
            TipoUsuarioId = SemillaInicial.TipoAdministradorId,
            Activo = true,
            PuedeAprobarCompras = puede
        };
        _context.Usuarios.Add(entidad);
        await _context.SaveChangesAsync();
        return entidad.Id;
    }

    private sealed record Catalogos(
        int ProveedorId,
        int OtroProveedorId,
        int ConstruccionId,
        int UnidadId,
        int LadrilloId,
        int CementoId);
}
