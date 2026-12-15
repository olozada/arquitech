using System.Text;
using Arquitectos.Application.ProveedorMateriales;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Arquitectos.Infrastructure.ProveedorMateriales;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Tests;

public sealed class CargueProductosProveedorTests : IDisposable
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly ArquitectosDbContext _context;
    private readonly ProveedorMaterialServicio _servicio;

    public CargueProductosProveedorTests()
    {
        _conexion.Open();
        _context = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options);
        _context.Database.EnsureCreated();
        _context.UnidadesMedida.Add(new UnidadMedida { Nombre = "UND", Activo = true });
        _context.SaveChanges();
        _servicio = new ProveedorMaterialServicio(_context);
    }

    [Fact]
    public async Task Dos_archivos_de_diez_codigos_distintos_dejan_veinte_productos()
    {
        var proveedor = await ProveedorAsync("Homec");

        var primero = await CargarAsync(proveedor, Archivo(Codigos("A", 10, "10")));
        var segundo = await CargarAsync(proveedor, Archivo(Codigos("B", 10, "12")));

        Assert.Equal(10, primero.ProductosNuevos);
        Assert.Equal(10, segundo.ProductosNuevos);
        Assert.Equal(20, await _context.ProveedorMateriales.CountAsync(item => item.ProveedorId == proveedor));
        Assert.Equal(20, await _context.ProveedorMateriales.CountAsync(item => item.ProveedorId == proveedor && item.Activo));
    }

    [Fact]
    public async Task El_segundo_archivo_que_repite_un_codigo_unifica_y_guarda_el_historial()
    {
        var proveedor = await ProveedorAsync("Homec");
        await CargarAsync(proveedor, Archivo(Codigos("A", 10, "10")));
        var repetido = Codigos("B", 9, "12").Prepend(("A1", "Producto A1", "40")).ToArray();

        var resultado = await CargarAsync(proveedor, Archivo(repetido));

        Assert.Equal(9, resultado.ProductosNuevos);
        Assert.Equal(1, resultado.Unificados);
        Assert.Equal(1, resultado.PreciosActualizados);
        Assert.Equal(19, await _context.ProveedorMateriales.CountAsync(item => item.ProveedorId == proveedor));
        var oferta = await _context.ProveedorMateriales.SingleAsync(item => item.CodigoProveedor == "A1");
        Assert.Equal(40m, oferta.Precio);
        Assert.Equal(1, await _context.ProveedorMaterialHistorial.CountAsync(item => item.PrecioAnterior != null));
        var cambio = await _context.ProveedorMaterialHistorial.SingleAsync(item => item.PrecioAnterior != null);
        Assert.Equal(10m, cambio.PrecioAnterior);
        Assert.Equal(40m, cambio.PrecioNuevo);
        var lista = await _context.ListasPrecioProveedor.OrderByDescending(item => item.Id).FirstAsync();
        Assert.Equal(1, lista.Unificados);
    }

    [Fact]
    public async Task El_mismo_codigo_en_otro_proveedor_no_se_unifica()
    {
        var homec = await ProveedorAsync("Homec");
        var ferre = await ProveedorAsync("Ferre");
        await CargarAsync(homec, Archivo([("SKU-1", "Tornillo", "10")]));

        await CargarAsync(ferre, Archivo([("SKU-1", "Tornillo ferretero", "80")]));

        var ofertas = await _context.ProveedorMateriales.Where(item => item.CodigoProveedor == "SKU-1").ToListAsync();
        Assert.Equal(2, ofertas.Count);
        Assert.Equal(10m, ofertas.Single(item => item.ProveedorId == homec).Precio);
        Assert.Equal(80m, ofertas.Single(item => item.ProveedorId == ferre).Precio);
    }

    [Fact]
    public async Task Un_codigo_igual_al_insumo_de_otro_proveedor_crea_un_producto_nuevo()
    {
        var homec = await ProveedorAsync("Homec");
        var ferre = await ProveedorAsync("Ferre");
        var ajeno = Insumo("SKU-9", "Ajeno", 5);
        _context.Insumos.Add(ajeno);
        await _context.SaveChangesAsync();
        _context.ProveedorMateriales.Add(new ProveedorMaterial
        {
            ProveedorId = ferre,
            InsumoId = ajeno.Id,
            Precio = 5,
            CodigoProveedor = "OTRO",
            Activo = true,
            FechaPrecio = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        var resultado = await CargarAsync(homec, Archivo([("SKU-9", "Propio", "15")]));

        Assert.Equal(1, resultado.ProductosNuevos);
        var propio = await _context.ProveedorMateriales.Include(item => item.Insumo).SingleAsync(item => item.ProveedorId == homec);
        Assert.NotEqual(ajeno.Id, propio.InsumoId);
        Assert.Equal("SKU-9", propio.CodigoProveedor);
        Assert.Equal(5m, ajeno.PrecioBase);
    }

    [Fact]
    public async Task El_codigo_repetido_en_el_archivo_deja_una_fila_y_avisa()
    {
        var proveedor = await ProveedorAsync("Homec");

        var resultado = await CargarAsync(proveedor, """
            codigo,descripcion,unidad,precio
            SKU-1,Primera,UND,10
            SKU-1,Segunda,UND,25
            """);

        Assert.Equal(1, resultado.ProductosNuevos);
        Assert.Equal(1, resultado.Omitidos);
        Assert.Contains(resultado.Avisos, aviso => aviso.Contains("Código SKU-1 repetido en las filas 2 y 3", StringComparison.Ordinal) && aviso.Contains("se tomó la fila 3", StringComparison.Ordinal));
        var oferta = await _context.ProveedorMateriales.Include(item => item.Insumo).SingleAsync();
        Assert.Equal(25m, oferta.Precio);
        Assert.Equal("Segunda", oferta.Insumo.Descripcion);
    }

    [Fact]
    public async Task Sin_codigo_el_segundo_cargue_reconoce_la_descripcion_y_conserva_el_codigo()
    {
        var proveedor = await ProveedorAsync("Homec");
        var mapeo = Mapeo(conCodigo: false);
        await CargarAsync(proveedor, """
            descripcion,unidad,precio
            Tornillo zinc,UND,10
            """, mapeo);

        var segundo = await CargarAsync(proveedor, """
            descripcion,unidad,precio
            Tornillo   zinc,UND,18
            """, mapeo);

        Assert.Equal(0, segundo.ProductosNuevos);
        Assert.Equal(1, segundo.Unificados);
        var oferta = await _context.ProveedorMateriales.SingleAsync();
        Assert.Equal("HOMEC-0001", oferta.CodigoProveedor);
        Assert.Equal(18m, oferta.Precio);
    }

    [Fact]
    public async Task El_producto_existente_no_cambia_el_precio_base_del_insumo()
    {
        var proveedor = await ProveedorAsync("Homec");
        var insumo = Insumo("INT-1", "Varilla", 999);
        _context.Insumos.Add(insumo);
        await _context.SaveChangesAsync();
        _context.ProveedorMateriales.Add(new ProveedorMaterial
        {
            ProveedorId = proveedor,
            InsumoId = insumo.Id,
            Precio = 10,
            CodigoProveedor = "SKU-1",
            Activo = true,
            FechaPrecio = DateTime.UtcNow
        });
        await _context.SaveChangesAsync();

        await CargarAsync(proveedor, Archivo([("SKU-1", "Varilla nueva", "80")]));

        await _context.Entry(insumo).ReloadAsync();
        Assert.Equal(999m, insumo.PrecioBase);
        Assert.Equal(80m, (await _context.ProveedorMateriales.SingleAsync()).Precio);
    }

    [Fact]
    public async Task La_unidad_desconocida_carga_el_producto_y_avisa()
    {
        var proveedor = await ProveedorAsync("Homec");

        var resultado = await CargarAsync(proveedor, Archivo([("SKU-1", "Balde", "10")], unidad: "QQQ"));

        Assert.Equal(1, resultado.ProductosNuevos);
        Assert.Contains(resultado.Avisos, aviso => aviso.Contains("QQQ", StringComparison.Ordinal) && aviso.Contains("Unidades de medida", StringComparison.Ordinal));
        Assert.Equal(1, await _context.ProveedorMateriales.CountAsync());
    }

    [Fact]
    public async Task La_vista_previa_clasifica_cada_fila_y_el_total()
    {
        var proveedor = await ProveedorAsync("Homec");
        await CargarAsync(proveedor, Archivo([("SKU", "Igual", "10"), ("SUBE", "Sube", "10")]));

        await using var archivo = Csv("""
            codigo,descripcion,unidad,precio
            NUEVO,Nuevo,UND,5
            SUBE,Sube,UND,25
            SKU,Igual,UND,10
            MAL,Mal,UND,abc
            """);
        var vista = await _servicio.PrevisualizarCargueAsync(proveedor, archivo, "lista.csv", null, CancellationToken.None);

        Assert.Equal(["Nuevo", "ActualizaPrecio", "SinCambio", "Omitido"], vista.Valor!.Comparacion!.Select(fila => fila.Accion).ToArray());
        Assert.Equal(3, vista.Valor.TotalResultante);
    }

    [Fact]
    public async Task El_alta_manual_exige_codigo_y_responde_conflicto_si_ya_existe()
    {
        var proveedor = await ProveedorAsync("Homec");
        var insumo = Insumo("INT-1", "Clavo", 10);
        var otro = Insumo("INT-2", "Puntilla", 10);
        _context.Insumos.AddRange(insumo, otro);
        await _context.SaveChangesAsync();

        var sinCodigo = await _servicio.AgregarAsync(
            proveedor,
            [new AgregarMaterialSolicitud { InsumoId = insumo.Id, Precio = 10, CodigoProveedor = "  " }],
            CancellationToken.None);
        Assert.Equal(EstadoProveedorMaterial.Invalido, sinCodigo.Estado);

        var alta = await _servicio.AgregarAsync(
            proveedor,
            [new AgregarMaterialSolicitud { InsumoId = insumo.Id, Precio = 10, CodigoProveedor = "SKU-1" }],
            CancellationToken.None);
        Assert.Equal(EstadoProveedorMaterial.Ok, alta.Estado);

        var repetido = await _servicio.AgregarAsync(
            proveedor,
            [new AgregarMaterialSolicitud { InsumoId = otro.Id, Precio = 12, CodigoProveedor = "sku-1" }],
            CancellationToken.None);
        Assert.Equal(EstadoProveedorMaterial.Duplicado, repetido.Estado);
    }

    [Fact]
    public async Task El_alta_manual_reactiva_el_producto_que_quedo_inactivo_al_unificar()
    {
        var proveedor = await ProveedorAsync("Homec");
        var viejo = Insumo("VIEJO", "Viejo", 10);
        var nuevo = Insumo("NUEVO", "Nuevo", 10);
        _context.Insumos.AddRange(viejo, nuevo);
        await _context.SaveChangesAsync();
        await _context.Database.ExecuteSqlRawAsync(
            """DROP INDEX IF EXISTS "UX_ProveedorMateriales_Proveedor_CodigoProveedor";""");
        _context.ProveedorMateriales.AddRange(
            new ProveedorMaterial
            {
                ProveedorId = proveedor,
                InsumoId = viejo.Id,
                Precio = 10,
                CodigoProveedor = "SKU",
                Activo = true,
                FechaPrecio = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new ProveedorMaterial
            {
                ProveedorId = proveedor,
                InsumoId = nuevo.Id,
                Precio = 20,
                CodigoProveedor = "SKU",
                Activo = true,
                FechaPrecio = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc)
            });
        await _context.SaveChangesAsync();

        await ProductosProveedorLlave.AplicarAsync(_context);
        var perdedor = await _context.ProveedorMateriales.SingleAsync(item => item.InsumoId == viejo.Id);
        Assert.False(perdedor.Activo);
        Assert.Null(perdedor.CodigoProveedor);

        var alta = await _servicio.AgregarAsync(
            proveedor,
            [new AgregarMaterialSolicitud { InsumoId = viejo.Id, Precio = 50, CodigoProveedor = "SKU-NUEVO" }],
            CancellationToken.None);
        Assert.Equal(EstadoProveedorMaterial.Ok, alta.Estado);

        await _context.Entry(perdedor).ReloadAsync();
        Assert.True(perdedor.Activo);
        Assert.Equal("SKU-NUEVO", perdedor.CodigoProveedor);
        Assert.Equal(50m, perdedor.Precio);
        var historial = await _context.ProveedorMaterialHistorial.SingleAsync(item => item.InsumoId == viejo.Id);
        Assert.Equal(10m, historial.PrecioAnterior);
        Assert.Equal(50m, historial.PrecioNuevo);

        var activo = await _servicio.AgregarAsync(
            proveedor,
            [new AgregarMaterialSolicitud { InsumoId = nuevo.Id, Precio = 30, CodigoProveedor = "OTRO" }],
            CancellationToken.None);
        Assert.Equal(EstadoProveedorMaterial.Duplicado, activo.Estado);
        Assert.Equal("El insumo ya está agregado al proveedor.", activo.Mensaje);

        var codigo = await _servicio.AgregarAsync(
            proveedor,
            [new AgregarMaterialSolicitud { InsumoId = viejo.Id, Precio = 60, CodigoProveedor = "SKU" }],
            CancellationToken.None);
        Assert.Equal(EstadoProveedorMaterial.Duplicado, codigo.Estado);
        Assert.Equal("El insumo ya está agregado al proveedor.", codigo.Mensaje);
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private async Task<int> ProveedorAsync(string nombre)
    {
        var proveedor = new Proveedor { Nombre = nombre, Activo = true };
        _context.Proveedores.Add(proveedor);
        await _context.SaveChangesAsync();
        return proveedor.Id;
    }

    private async Task<ResultadoCargueDto> CargarAsync(int proveedorId, string csv, MapeoProductosDto? mapeo = null)
    {
        await using var archivo = Csv(csv);
        var resultado = await _servicio.CargarProductosAsync(
            proveedorId,
            archivo,
            "lista.csv",
            mapeo ?? Mapeo(true),
            new DateOnly(2026, 12, 14),
            1,
            CancellationToken.None);
        Assert.Equal(EstadoProveedorMaterial.Ok, resultado.Estado);
        return resultado.Valor!;
    }

    private static MapeoProductosDto Mapeo(bool conCodigo) => new()
    {
        Codigo = conCodigo ? "codigo" : "",
        Descripcion = "descripcion",
        Unidad = "unidad",
        Precio = "precio"
    };

    private static string Archivo((string Codigo, string Descripcion, string Precio)[] filas, string unidad = "UND")
    {
        var texto = new StringBuilder("codigo,descripcion,unidad,precio\n");
        foreach (var fila in filas)
        {
            texto.Append(fila.Codigo).Append(',').Append(fila.Descripcion).Append(',').Append(unidad).Append(',').Append(fila.Precio).Append('\n');
        }

        return texto.ToString();
    }

    private static (string Codigo, string Descripcion, string Precio)[] Codigos(string prefijo, int cantidad, string precio) =>
        Enumerable.Range(1, cantidad).Select(numero => ($"{prefijo}{numero}", $"Producto {prefijo}{numero}", precio)).ToArray();

    private static MemoryStream Csv(string contenido) => new(Encoding.UTF8.GetBytes(contenido));

    private static Insumo Insumo(string codigo, string descripcion, decimal precio) => new()
    {
        Codigo = codigo,
        Descripcion = descripcion,
        Tipo = TipoInsumo.Material,
        UnidadCompra = "UND",
        UnidadUso = "UND",
        PrecioBase = precio,
        CantidadPorUnidad = 1,
        PrecioUnitario = precio,
        FechaPrecio = DateTime.UtcNow,
        Activo = true
    };
}
