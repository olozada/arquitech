using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ToleranciaPrecioValor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ToleranciaAplicadaValor",
                table: "Facturas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.InsertData(
                table: "ParametroCompras",
                columns: new[] { "Clave", "Descripcion", "ModificadoEn", "ModificadoPorId", "Valor" },
                values: new object[] { "ToleranciaPrecioValor", "Diferencia de precio por unidad que se acepta sin revisión, además del porcentaje", null, null, 0m });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ParametroCompras",
                keyColumn: "Clave",
                keyValue: "ToleranciaPrecioValor");

            migrationBuilder.DropColumn(
                name: "ToleranciaAplicadaValor",
                table: "Facturas");
        }
    }
}
