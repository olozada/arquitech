using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Arquitectos.Infrastructure.ProveedorMateriales;

/// <summary>
/// Completa códigos vacíos y unifica duplicados (ProveedorId, CodigoProveedor).
/// La migración ejecuta <see cref="Script"/>; este método cubre la misma regla en pruebas.
/// </summary>
internal static class ProductosProveedorLlave
{
    public const string Script = """
        UPDATE dbo.ProveedorMateriales
        SET CodigoProveedor = NULL
        WHERE CodigoProveedor IS NOT NULL AND LTRIM(RTRIM(CodigoProveedor)) = N'';

        UPDATE pm
        SET pm.CodigoProveedor = LEFT(LTRIM(RTRIM(i.Codigo)), 60)
        FROM dbo.ProveedorMateriales pm
        INNER JOIN dbo.Insumos i ON i.Id = pm.InsumoId
        WHERE pm.CodigoProveedor IS NULL
          AND i.Codigo IS NOT NULL
          AND LTRIM(RTRIM(i.Codigo)) <> N'';

        IF OBJECT_ID('tempdb..#ProductosProveedorDuplicados') IS NOT NULL
            DROP TABLE #ProductosProveedorDuplicados;

        SELECT
            pm.ProveedorId,
            pm.InsumoId,
            pm.CodigoProveedor,
            ROW_NUMBER() OVER (
                PARTITION BY pm.ProveedorId, pm.CodigoProveedor
                ORDER BY CASE WHEN pm.FechaPrecio IS NULL THEN 1 ELSE 0 END, pm.FechaPrecio DESC, pm.InsumoId DESC
            ) AS Fila
        INTO #ProductosProveedorDuplicados
        FROM dbo.ProveedorMateriales pm
        WHERE pm.CodigoProveedor IS NOT NULL;

        UPDATE h
        SET h.InsumoId = conservado.InsumoId
        FROM dbo.ProveedorMaterialHistorial h
        INNER JOIN #ProductosProveedorDuplicados perdedor
            ON perdedor.Fila > 1
           AND h.ProveedorId = perdedor.ProveedorId
           AND h.InsumoId = perdedor.InsumoId
        INNER JOIN #ProductosProveedorDuplicados conservado
            ON conservado.Fila = 1
           AND conservado.ProveedorId = perdedor.ProveedorId
           AND conservado.CodigoProveedor = perdedor.CodigoProveedor
        WHERE h.InsumoId <> conservado.InsumoId;

        UPDATE pm
        SET pm.Activo = 0,
            pm.CodigoProveedor = NULL
        FROM dbo.ProveedorMateriales pm
        INNER JOIN #ProductosProveedorDuplicados perdedor
            ON perdedor.Fila > 1
           AND pm.ProveedorId = perdedor.ProveedorId
           AND pm.InsumoId = perdedor.InsumoId
        WHERE pm.CodigoProveedor IS NOT NULL;

        DECLARE @informe nvarchar(max) = (
            SELECT STRING_AGG(CONCAT(N'Proveedor ', ProveedorId, N': ', Cantidad), N'; ')
            FROM (
                SELECT ProveedorId, COUNT(*) AS Cantidad
                FROM #ProductosProveedorDuplicados
                WHERE Fila > 1
                GROUP BY ProveedorId
            ) resumen
        );
        IF @informe IS NOT NULL
            PRINT N'ProductosProveedorLlaveCodigo unificó ' + @informe;
        ELSE
            PRINT N'ProductosProveedorLlaveCodigo: no había códigos duplicados.';

        DROP TABLE #ProductosProveedorDuplicados;

        UPDATE dbo.MenuOpciones
        SET Descripcion = N'Productos por proveedor',
            Url = N'/admin/productos-proveedor'
        WHERE Id = 10;

        DELETE FROM dbo.MenuOpcionTipoUsuario
        WHERE MenuOpcionId IN (27, 33);
        """;

    public static async Task<IReadOnlyList<(int ProveedorId, int Unificados)>> AplicarAsync(
        ArquitectosDbContext contexto,
        CancellationToken cancellationToken = default)
    {
        var materiales = await contexto.ProveedorMateriales.Include(item => item.Insumo).ToListAsync(cancellationToken);
        foreach (var material in materiales.Where(item => string.IsNullOrWhiteSpace(item.CodigoProveedor)))
        {
            var codigo = material.Insumo.Codigo?.Trim();
            if (string.IsNullOrEmpty(codigo))
            {
                continue;
            }

            material.CodigoProveedor = codigo.Length <= 60 ? codigo : codigo[..60];
        }

        var resumen = new List<(int ProveedorId, int Unificados)>();
        var grupos = materiales
            .Where(item => !string.IsNullOrWhiteSpace(item.CodigoProveedor))
            .GroupBy(item => (item.ProveedorId, Clave: item.CodigoProveedor!.Trim().ToLowerInvariant()))
            .Where(grupo => grupo.Count() > 1);
        foreach (var grupo in grupos)
        {
            var ordenados = grupo
                .OrderByDescending(item => item.FechaPrecio ?? DateTime.MinValue)
                .ThenByDescending(item => item.InsumoId)
                .ToList();
            var conservado = ordenados[0];
            var perdedores = ordenados.Skip(1).ToList();
            var ids = perdedores.Select(item => item.InsumoId).ToHashSet();
            var historial = await contexto.ProveedorMaterialHistorial
                .Where(item => item.ProveedorId == conservado.ProveedorId && ids.Contains(item.InsumoId))
                .ToListAsync(cancellationToken);
            foreach (var fila in historial)
            {
                fila.InsumoId = conservado.InsumoId;
            }

            foreach (var perdedor in perdedores)
            {
                perdedor.Activo = false;
                perdedor.CodigoProveedor = null;
            }

            resumen.Add((conservado.ProveedorId, perdedores.Count));
        }

        await contexto.SaveChangesAsync(cancellationToken);
        return resumen;
    }
}
