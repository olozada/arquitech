using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReasignarLineasVersionesCerradas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE TABLE #CadenaItem (DestinoId int NOT NULL, OrigenId int NOT NULL);

                WITH cadena AS (
                    SELECT destino.Id AS DestinoId, origen.Id AS OrigenId, 1 AS Nivel
                    FROM PresupuestoItems AS destino
                    INNER JOIN PresupuestoCapitulos AS capDestino ON capDestino.Id = destino.CapituloId
                    INNER JOIN Presupuestos AS presDestino ON presDestino.Id = capDestino.PresupuestoId
                    INNER JOIN PresupuestoItems AS origen ON origen.Id = destino.ItemOrigenId
                    WHERE presDestino.Estado = 2
                      AND presDestino.ConstruccionId IS NOT NULL
                      AND presDestino.Id = (
                          SELECT TOP (1) vigente.Id
                          FROM Presupuestos AS vigente
                          WHERE vigente.ConstruccionId = presDestino.ConstruccionId
                            AND vigente.Estado = 2
                          ORDER BY vigente.Version DESC, vigente.Id DESC)

                    UNION ALL

                    SELECT cadena.DestinoId, anterior.Id, cadena.Nivel + 1
                    FROM cadena
                    INNER JOIN PresupuestoItems AS actual ON actual.Id = cadena.OrigenId
                    INNER JOIN PresupuestoItems AS anterior ON anterior.Id = actual.ItemOrigenId
                    WHERE cadena.Nivel < 50
                )
                INSERT INTO #CadenaItem (DestinoId, OrigenId)
                SELECT DestinoId, OrigenId
                FROM cadena
                OPTION (MAXRECURSION 50);

                UPDATE detalle
                SET detalle.PresupuestoItemId = unico.DestinoId
                FROM ActaDetalles AS detalle
                INNER JOIN (
                    SELECT OrigenId, MIN(DestinoId) AS DestinoId
                    FROM #CadenaItem
                    GROUP BY OrigenId
                    HAVING COUNT(DISTINCT DestinoId) = 1
                ) AS unico ON unico.OrigenId = detalle.PresupuestoItemId
                INNER JOIN PresupuestoItems AS item ON item.Id = detalle.PresupuestoItemId
                INNER JOIN PresupuestoCapitulos AS capitulo ON capitulo.Id = item.CapituloId
                INNER JOIN Presupuestos AS presupuesto ON presupuesto.Id = capitulo.PresupuestoId
                WHERE presupuesto.Estado = 3
                  AND detalle.PresupuestoItemId <> unico.DestinoId;

                UPDATE detalle
                SET detalle.PresupuestoItemId = unico.DestinoId
                FROM OrdenCompraDetalles AS detalle
                INNER JOIN (
                    SELECT OrigenId, MIN(DestinoId) AS DestinoId
                    FROM #CadenaItem
                    GROUP BY OrigenId
                    HAVING COUNT(DISTINCT DestinoId) = 1
                ) AS unico ON unico.OrigenId = detalle.PresupuestoItemId
                INNER JOIN PresupuestoItems AS item ON item.Id = detalle.PresupuestoItemId
                INNER JOIN PresupuestoCapitulos AS capitulo ON capitulo.Id = item.CapituloId
                INNER JOIN Presupuestos AS presupuesto ON presupuesto.Id = capitulo.PresupuestoId
                WHERE presupuesto.Estado = 3
                  AND detalle.PresupuestoItemId <> unico.DestinoId;

                DROP TABLE #CadenaItem;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
