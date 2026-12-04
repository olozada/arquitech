using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LineaNoPresupuestada : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MotivoNoPresupuestado",
                table: "OrdenCompraDetalles",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NoPresupuestado",
                table: "OrdenCompraDetalles",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MotivoNoPresupuestado",
                table: "ActaDetalles",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NoPresupuestado",
                table: "ActaDetalles",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MotivoNoPresupuestado",
                table: "OrdenCompraDetalles");

            migrationBuilder.DropColumn(
                name: "NoPresupuestado",
                table: "OrdenCompraDetalles");

            migrationBuilder.DropColumn(
                name: "MotivoNoPresupuestado",
                table: "ActaDetalles");

            migrationBuilder.DropColumn(
                name: "NoPresupuestado",
                table: "ActaDetalles");
        }
    }
}
