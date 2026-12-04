using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PresupuestoItemOrigen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ItemOrigenId",
                table: "PresupuestoItems",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_PresupuestoItems_ItemOrigenId",
                table: "PresupuestoItems",
                column: "ItemOrigenId");

            migrationBuilder.AddForeignKey(
                name: "FK_PresupuestoItems_PresupuestoItems_ItemOrigenId",
                table: "PresupuestoItems",
                column: "ItemOrigenId",
                principalTable: "PresupuestoItems",
                principalColumn: "Id");

            migrationBuilder.Sql(
                """
                UPDATE destino
                SET destino.ItemOrigenId = unico.OrigenId
                FROM PresupuestoItems AS destino
                INNER JOIN (
                    SELECT destinoItem.Id AS DestinoId, MIN(origen.Id) AS OrigenId
                    FROM PresupuestoItems AS destinoItem
                    INNER JOIN PresupuestoCapitulos AS capDestino ON capDestino.Id = destinoItem.CapituloId
                    INNER JOIN Presupuestos AS presDestino ON presDestino.Id = capDestino.PresupuestoId
                    INNER JOIN Presupuestos AS presOrigen
                        ON presOrigen.ConstruccionId = presDestino.ConstruccionId
                       AND presOrigen.Version = presDestino.Version - 1
                    INNER JOIN PresupuestoCapitulos AS capOrigen
                        ON capOrigen.PresupuestoId = presOrigen.Id
                       AND capOrigen.Numero = capDestino.Numero
                    INNER JOIN PresupuestoItems AS origen
                        ON origen.CapituloId = capOrigen.Id
                       AND origen.Codigo = destinoItem.Codigo
                    WHERE destinoItem.ItemOrigenId IS NULL
                      AND presDestino.ConstruccionId IS NOT NULL
                    GROUP BY destinoItem.Id
                    HAVING COUNT(*) = 1
                ) AS unico ON unico.DestinoId = destino.Id
                WHERE destino.ItemOrigenId IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PresupuestoItems_PresupuestoItems_ItemOrigenId",
                table: "PresupuestoItems");

            migrationBuilder.DropIndex(
                name: "IX_PresupuestoItems_ItemOrigenId",
                table: "PresupuestoItems");

            migrationBuilder.DropColumn(
                name: "ItemOrigenId",
                table: "PresupuestoItems");
        }
    }
}
