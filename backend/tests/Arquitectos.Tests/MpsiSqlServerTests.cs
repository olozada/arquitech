using System.Data;
using Arquitectos.Application.Mpsi;
using Arquitectos.Domain.Entidades;
using Arquitectos.Domain.Mpsi;
using Arquitectos.Infrastructure.Mpsi;
using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Arquitectos.Tests;

public class MpsiSqlServerTests
{
    [Fact]
    public async Task El_codigo_oficial_sale_de_la_secuencia_de_sql_server()
    {
        await using var contexto = Contexto();
        await AbrirAsync(contexto);
        var primero = await CodigosProducto.SiguienteAsync(contexto, CancellationToken.None);
        var segundo = await CodigosProducto.SiguienteAsync(contexto, CancellationToken.None);
        Assert.Matches("^MAT-\\d{6,}$", primero);
        Assert.Matches("^MAT-\\d{6,}$", segundo);
        Assert.NotEqual(primero, segundo);
        Assert.True(Numero(segundo) > Numero(primero));

        if (await contexto.Set<Product>().CountAsync() == 0)
        {
            await contexto.Database.ExecuteSqlRawAsync(
                "ALTER SEQUENCE mpsi.ProductCodeSeq RESTART WITH 1");
        }
    }

    [Fact]
    public async Task La_auditoria_guarda_usuario_y_correlation_id_leible_con_JSON_VALUE()
    {
        await using var contexto = Contexto();
        await AbrirAsync(contexto);
        await using var transaccion = await contexto.Database.BeginTransactionAsync();
        var json = AuditoriaMpsi.Cambios(OperacionMpsi.AprobarMapping, "corr-json-value");
        contexto.Auditorias.Add(new Auditoria
        {
            Fecha = DateTime.UtcNow,
            UsuarioId = 1,
            Entidad = "mpsi.Product",
            EntidadId = "0",
            Accion = AccionAuditoria.Aprobar,
            CambiosJson = json,
            Origen = "web"
        });
        await contexto.SaveChangesAsync();

        var conexion = contexto.Database.GetDbConnection();
        await using var comando = conexion.CreateCommand();
        comando.Transaction = contexto.Database.CurrentTransaction!.GetDbTransaction();
        comando.CommandText = """
            SELECT UsuarioId,
                   JSON_VALUE(CambiosJson, '$.operacion'),
                   JSON_VALUE(CambiosJson, '$.correlationId')
            FROM dbo.Auditoria
            WHERE Entidad = N'mpsi.Product' AND EntidadId = N'0'
            """;
        int? usuario;
        string? operacion;
        string? correlacion;
        await using (var lector = await comando.ExecuteReaderAsync())
        {
            Assert.True(await lector.ReadAsync());
            usuario = lector.GetInt32(0);
            operacion = lector.GetString(1);
            correlacion = lector.GetString(2);
        }

        Assert.Equal(1, usuario);
        Assert.Equal(OperacionMpsi.AprobarMapping, operacion);
        Assert.Equal("corr-json-value", correlacion);
        await transaccion.RollbackAsync();
    }

    private static ArquitectosDbContext Contexto() =>
        new ArquitectosDbContextFactory().CreateDbContext([]);

    private static async Task AbrirAsync(ArquitectosDbContext contexto)
    {
        try
        {
            await contexto.Database.OpenConnectionAsync();
        }
        catch (Exception)
        {
            throw new InvalidOperationException(
                "No se pudo abrir el SQL Server de desarrollo. La prueba no imprime la cadena de conexión.");
        }

        var conexion = contexto.Database.GetDbConnection();
        await using var comando = conexion.CreateCommand();
        comando.CommandText = """
            SELECT DB_NAME(),
                   CASE WHEN CAST(CONNECTIONPROPERTY('client_net_address') AS nvarchar(128)) = N'<local machine>' THEN 1 ELSE 0 END
            """;
        await using var lector = await comando.ExecuteReaderAsync();
        Assert.True(await lector.ReadAsync());
        var baseDatos = lector.GetString(0);
        var local = lector.GetInt32(1) == 1;
        Assert.True(
            baseDatos == "ARQUITECTOS"
            || baseDatos.EndsWith("_DEV", StringComparison.OrdinalIgnoreCase)
            || baseDatos.EndsWith("_TEST", StringComparison.OrdinalIgnoreCase)
            || baseDatos.EndsWith("_QA", StringComparison.OrdinalIgnoreCase)
            || baseDatos.EndsWith("_E2E", StringComparison.OrdinalIgnoreCase),
            "La prueba de SQL Server solo corre contra la base de desarrollo.");
        Assert.True(local, "La prueba de SQL Server solo corre contra la instancia local.");
    }

    private static int Numero(string codigo) =>
        int.Parse(codigo["MAT-".Length..], System.Globalization.CultureInfo.InvariantCulture);
}
