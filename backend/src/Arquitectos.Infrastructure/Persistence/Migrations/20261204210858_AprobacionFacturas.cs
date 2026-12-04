using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AprobacionFacturas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PuedeAprobarCompras",
                table: "Usuarios",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "AprobacionSinSegregacion",
                table: "Facturas",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.InsertData(
                table: "ParametroCompras",
                columns: new[] { "Clave", "Descripcion", "ModificadoEn", "ModificadoPorId", "Valor" },
                values: new object[] { "UmbralAprobacionDiferencia", "Pesos de diferencia de la factura desde los cuales solo aprueba un aprobador de compras", null, null, 500000m });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "ParametroCompras",
                keyColumn: "Clave",
                keyValue: "UmbralAprobacionDiferencia");

            migrationBuilder.DropColumn(
                name: "PuedeAprobarCompras",
                table: "Usuarios");

            migrationBuilder.DropColumn(
                name: "AprobacionSinSegregacion",
                table: "Facturas");
        }
    }
}
