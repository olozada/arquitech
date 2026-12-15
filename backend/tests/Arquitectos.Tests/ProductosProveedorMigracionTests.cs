using Arquitectos.Application.Usuarios;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Arquitectos.Infrastructure.ProveedorMateriales;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Tests;

public sealed class ProductosProveedorMigracionTests : IDisposable
{
    private readonly SqliteConnection _conexion = new("Data Source=:memory:");
    private readonly ArquitectosDbContext _context;

    public ProductosProveedorMigracionTests()
    {
        _conexion.Open();
        _context = new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(_conexion).Options);
        _context.Database.EnsureCreated();
    }

    [Fact]
    public async Task La_migracion_unifica_duplicados_completa_codigos_y_crea_el_indice()
    {
        var indice = _context.Model.FindEntityType(typeof(ProveedorMaterial))!
            .GetIndexes()
            .Single(item => item.Properties.Any(propiedad => propiedad.Name == nameof(ProveedorMaterial.CodigoProveedor)) && item.IsUnique);
        Assert.Equal("UX_ProveedorMateriales_Proveedor_CodigoProveedor", indice.GetDatabaseName());
        Assert.Contains("CodigoProveedor", indice.GetFilter(), StringComparison.Ordinal);
        Assert.Contains("Activo = 0", ProductosProveedorLlave.Script, StringComparison.Ordinal);
        Assert.Contains("CodigoProveedor = NULL", ProductosProveedorLlave.Script, StringComparison.Ordinal);
        Assert.Contains("Productos por proveedor", ProductosProveedorLlave.Script, StringComparison.Ordinal);
        Assert.Contains("/admin/productos-proveedor", ProductosProveedorLlave.Script, StringComparison.Ordinal);
        Assert.Contains("MenuOpcionId IN (27, 33)", ProductosProveedorLlave.Script, StringComparison.Ordinal);

        var menu = await _context.MenuOpciones.SingleAsync(opcion => opcion.Id == 10);
        Assert.Equal("Productos por proveedor", menu.Descripcion);
        Assert.Equal("/admin/productos-proveedor", menu.Url);
        Assert.Equal(2, await _context.MenuOpciones.CountAsync(opcion => opcion.Id == 27 || opcion.Id == 33));
        Assert.Equal(0, await _context.MenuOpcionTipoUsuario.CountAsync(permiso => permiso.MenuOpcionId == 27 || permiso.MenuOpcionId == 33));

        await _context.Database.ExecuteSqlRawAsync(
            """DROP INDEX IF EXISTS "UX_ProveedorMateriales_Proveedor_CodigoProveedor";""");

        var proveedor = new Proveedor { Nombre = "Homec", Activo = true };
        var viejo = Insumo("VIEJO", "Viejo");
        var nuevo = Insumo("NUEVO", "Nuevo");
        var vacio = Insumo("RELLENO", "Sin código");
        _context.AddRange(proveedor, viejo, nuevo, vacio);
        await _context.SaveChangesAsync();
        var lista = new ListaPrecioProveedor
        {
            ProveedorId = proveedor.Id,
            VigenteDesde = new DateOnly(2026, 1, 1),
            Archivo = "lista.csv",
            UsuarioId = 1,
            FechaRegistro = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        };
        _context.ListasPrecioProveedor.Add(lista);
        _context.ProveedorMateriales.AddRange(
            new ProveedorMaterial
            {
                ProveedorId = proveedor.Id,
                InsumoId = viejo.Id,
                Precio = 10,
                CodigoProveedor = "SKU",
                Activo = true,
                FechaPrecio = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new ProveedorMaterial
            {
                ProveedorId = proveedor.Id,
                InsumoId = nuevo.Id,
                Precio = 20,
                CodigoProveedor = "SKU",
                Activo = true,
                FechaPrecio = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc)
            },
            new ProveedorMaterial
            {
                ProveedorId = proveedor.Id,
                InsumoId = vacio.Id,
                Precio = 8,
                CodigoProveedor = null,
                Activo = true
            });
        await _context.SaveChangesAsync();
        _context.ProveedorMaterialHistorial.Add(new ProveedorMaterialHistorial
        {
            ProveedorId = proveedor.Id,
            InsumoId = viejo.Id,
            PrecioAnterior = 9,
            PrecioNuevo = 10,
            ListaPrecioProveedorId = lista.Id,
            Fecha = lista.FechaRegistro
        });
        await _context.SaveChangesAsync();

        var resumen = await ProductosProveedorLlave.AplicarAsync(_context);

        Assert.Equal((proveedor.Id, 1), Assert.Single(resumen));
        var conservado = await _context.ProveedorMateriales.SingleAsync(item => item.InsumoId == nuevo.Id);
        var descartado = await _context.ProveedorMateriales.SingleAsync(item => item.InsumoId == viejo.Id);
        var completado = await _context.ProveedorMateriales.SingleAsync(item => item.InsumoId == vacio.Id);
        Assert.True(conservado.Activo);
        Assert.Equal("SKU", conservado.CodigoProveedor);
        Assert.False(descartado.Activo);
        Assert.Null(descartado.CodigoProveedor);
        Assert.Equal("RELLENO", completado.CodigoProveedor);
        var historial = await _context.ProveedorMaterialHistorial.SingleAsync();
        Assert.Equal(nuevo.Id, historial.InsumoId);

        await _context.Database.ExecuteSqlRawAsync(
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "UX_ProveedorMateriales_Proveedor_CodigoProveedor"
            ON "ProveedorMateriales" ("ProveedorId", "CodigoProveedor")
            WHERE "CodigoProveedor" IS NOT NULL;
            """);
        await using var comando = _context.Database.GetDbConnection().CreateCommand();
        comando.CommandText = "SELECT name FROM sqlite_master WHERE type = 'index' AND name = 'UX_ProveedorMateriales_Proveedor_CodigoProveedor'";
        var nombre = (string?)await comando.ExecuteScalarAsync();
        Assert.Equal("UX_ProveedorMateriales_Proveedor_CodigoProveedor", nombre);
    }

    [Fact]
    public async Task El_administrador_ve_productos_por_proveedor_y_los_demas_perfiles_conservan_sus_opciones()
    {
        var opciones = await _context.MenuOpciones.AsNoTracking().ToListAsync();
        var permisos = await _context.MenuOpcionTipoUsuario.AsNoTracking().ToListAsync();
        var nombres = opciones.ToDictionary(opcion => opcion.Id, opcion => opcion.Descripcion);

        var admin = permisos
            .Where(permiso => permiso.TipoUsuarioId == PerfilesUsuario.Administrador)
            .Select(permiso => nombres[permiso.MenuOpcionId])
            .ToHashSet();
        Assert.Contains("Productos por proveedor", admin);
        Assert.DoesNotContain("Cargue de productos", admin);
        Assert.DoesNotContain("Listas de precios", admin);
        Assert.Contains("Insumos", admin);
        Assert.Contains("Unidades de medida", admin);
        Assert.Equal(0, permisos.Count(permiso => permiso.MenuOpcionId is 27 or 33));

        var bajoCompras = opciones.Where(opcion => opcion.Id is 8 or 9 or 10 or 27 or 33).OrderBy(opcion => opcion.Orden).ToList();
        Assert.Equal([5, 6, 7, 8, 9], bajoCompras.Select(opcion => opcion.Orden).ToArray());
        Assert.All(bajoCompras, opcion => Assert.Equal(28, opcion.PadreId));
        Assert.Equal(
            ["Insumos", "Unidades de medida", "Cargue de productos", "Listas de precios", "Productos por proveedor"],
            bajoCompras.Select(opcion => opcion.Descripcion).ToArray());

        var conservados = new Dictionary<int, int[]>
        {
            [PerfilesUsuario.Arquitecto] = [11, 16, 18, 19, 24, 28, 29],
            [PerfilesUsuario.Contratista] = [11, 16, 24],
            [PerfilesUsuario.Revisor] = [11, 16, 24, 28, 29],
            [PerfilesUsuario.Almacenista] = [16, 28, 30],
        };
        foreach (var (tipo, esperados) in conservados)
        {
            var actuales = permisos.Where(permiso => permiso.TipoUsuarioId == tipo).Select(permiso => permiso.MenuOpcionId).OrderBy(id => id).ToArray();
            Assert.Equal(esperados.OrderBy(id => id).ToArray(), actuales);
        }
    }

    public void Dispose()
    {
        _context.Dispose();
        _conexion.Dispose();
    }

    private static Insumo Insumo(string codigo, string descripcion) => new()
    {
        Codigo = codigo,
        Descripcion = descripcion,
        Tipo = TipoInsumo.Material,
        UnidadCompra = "UND",
        UnidadUso = "UND",
        PrecioBase = 1,
        CantidadPorUnidad = 1,
        PrecioUnitario = 1,
        FechaPrecio = DateTime.UtcNow,
        Activo = true
    };
}
