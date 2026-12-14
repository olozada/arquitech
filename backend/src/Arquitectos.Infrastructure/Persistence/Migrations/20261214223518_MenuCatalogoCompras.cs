using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MenuCatalogoCompras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 8,
                columns: new[] { "Orden", "PadreId" },
                values: new object[] { 5, 28 });

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 9,
                columns: new[] { "Orden", "PadreId" },
                values: new object[] { 6, 28 });

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 10,
                column: "PadreId",
                value: 28);

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 27,
                columns: new[] { "Orden", "PadreId" },
                values: new object[] { 7, 28 });

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 33,
                columns: new[] { "Orden", "PadreId" },
                values: new object[] { 8, 28 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 8,
                columns: new[] { "Orden", "PadreId" },
                values: new object[] { 7, 1 });

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 9,
                columns: new[] { "Orden", "PadreId" },
                values: new object[] { 8, 1 });

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 10,
                column: "PadreId",
                value: 1);

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 27,
                columns: new[] { "Orden", "PadreId" },
                values: new object[] { 9, 1 });

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 33,
                columns: new[] { "Orden", "PadreId" },
                values: new object[] { 9, 1 });
        }
    }
}
