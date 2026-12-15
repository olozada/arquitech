using System.Text;
using Arquitectos.Application.ProveedorMateriales;
using Arquitectos.Domain.Entidades;
using Arquitectos.Infrastructure.Persistence;
using Arquitectos.Infrastructure.ProveedorMateriales;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Tests;

public sealed class CargueProductosParaleloTests
{
    [Fact]
    public async Task Dos_cargues_en_paralelo_del_mismo_proveedor_no_duplican_productos()
    {
        var cadena = Cadena("cargue-mismo");
        await using var ancla = new SqliteConnection(cadena);
        await ancla.OpenAsync();
        await using var preparacion = Contexto(cadena);
        await preparacion.Database.EnsureCreatedAsync();
        preparacion.UnidadesMedida.Add(new UnidadMedida { Nombre = "UND", Activo = true });
        var proveedor = new Proveedor { Nombre = "Homec", Activo = true };
        preparacion.Proveedores.Add(proveedor);
        await preparacion.SaveChangesAsync();

        await using var uno = Contexto(cadena);
        await using var dos = Contexto(cadena);
        var resultados = await Task.WhenAll(
            Cargar(uno, proveedor.Id),
            Cargar(dos, proveedor.Id));

        var correctos = resultados.Count(item => item.Estado == EstadoProveedorMaterial.Ok);
        var conflictos = resultados.Where(item => item.Estado == EstadoProveedorMaterial.Duplicado).ToList();
        Assert.True(
            correctos == 2 || (correctos == 1 && conflictos.Count == 1),
            string.Join(" | ", resultados.Select(item => $"{item.Estado}: {item.Mensaje}")));
        Assert.All(conflictos, item => Assert.Equal(ProveedorMaterialServicio.MensajeCargueCambio, item.Mensaje));

        await using var lectura = Contexto(cadena);
        var codigos = await lectura.ProveedorMateriales
            .Where(item => item.ProveedorId == proveedor.Id)
            .Select(item => item.CodigoProveedor)
            .ToListAsync();
        Assert.Equal(["SKU-1"], codigos);
    }

    [Fact]
    public async Task Dos_cargues_en_paralelo_de_proveedores_distintos_terminan_bien()
    {
        var cadena = Cadena("cargue-distinto");
        await using var ancla = new SqliteConnection(cadena);
        await ancla.OpenAsync();
        await using var preparacion = Contexto(cadena);
        await preparacion.Database.EnsureCreatedAsync();
        preparacion.UnidadesMedida.Add(new UnidadMedida { Nombre = "UND", Activo = true });
        var homec = new Proveedor { Nombre = "Homec", Activo = true };
        var ferre = new Proveedor { Nombre = "Ferre", Activo = true };
        preparacion.Proveedores.AddRange(homec, ferre);
        await preparacion.SaveChangesAsync();

        await using var uno = Contexto(cadena);
        await using var dos = Contexto(cadena);
        var resultados = await Task.WhenAll(
            Cargar(uno, homec.Id),
            Cargar(dos, ferre.Id));

        Assert.Equal(2, resultados.Count(item => item.Estado == EstadoProveedorMaterial.Ok));
        await using var lectura = Contexto(cadena);
        Assert.Equal(1, await lectura.ProveedorMateriales.CountAsync(item => item.ProveedorId == homec.Id && item.CodigoProveedor == "SKU-1"));
        Assert.Equal(1, await lectura.ProveedorMateriales.CountAsync(item => item.ProveedorId == ferre.Id && item.CodigoProveedor == "SKU-1"));
    }

    private static string Cadena(string nombre) =>
        new SqliteConnectionStringBuilder
        {
            DataSource = nombre,
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
        }.ToString();

    private static ArquitectosDbContext Contexto(string cadena)
    {
        var conexion = new SqliteConnection(cadena);
        conexion.Open();
        using var pragma = conexion.CreateCommand();
        pragma.CommandText = "PRAGMA busy_timeout = 30000;";
        pragma.ExecuteNonQuery();
        return new ArquitectosDbContext(new DbContextOptionsBuilder<ArquitectosDbContext>().UseSqlite(conexion).Options);
    }

    private static async Task<ResultadoProveedorMaterial<ResultadoCargueDto>> Cargar(ArquitectosDbContext contexto, int proveedorId)
    {
        var servicio = new ProveedorMaterialServicio(contexto);
        await using var archivo = new MemoryStream(Encoding.UTF8.GetBytes(
            """
            codigo,descripcion,unidad,precio
            SKU-1,Tornillo,UND,10
            """));
        return await servicio.CargarProductosAsync(
            proveedorId,
            archivo,
            "lista.csv",
            new MapeoProductosDto { Codigo = "codigo", Descripcion = "descripcion", Unidad = "unidad", Precio = "precio" },
            new DateOnly(2026, 12, 14),
            1,
            CancellationToken.None);
    }
}
