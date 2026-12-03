using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ArquitectosDbContext))]
[Migration("20261202193000_CotizacionPricing")]
public partial class CotizacionPricing : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "CotizacionesPricing",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                CreadaEn = table.Column<DateTime>(type: "datetime2", nullable: false),
                Nombre = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                Numero = table.Column<int>(type: "int", nullable: false),
                UsuarioId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CotizacionesPricing", x => x.Id);
                table.ForeignKey(
                    name: "FK_CotizacionesPricing_Usuarios_UsuarioId",
                    column: x => x.UsuarioId,
                    principalTable: "Usuarios",
                    principalColumn: "Id");
            });

        migrationBuilder.CreateTable(
            name: "CotizacionPricingDetalles",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                Cantidad = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                Ciudad = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                CotizacionPricingId = table.Column<int>(type: "int", nullable: false),
                Ean = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                Enlace = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                FechaDato = table.Column<DateOnly>(type: "date", nullable: true),
                Marca = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                Nombre = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Precio = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Subtotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CotizacionPricingDetalles", x => x.Id);
                table.ForeignKey(
                    name: "FK_CotizacionPricingDetalles_CotizacionesPricing_CotizacionPricingId",
                    column: x => x.CotizacionPricingId,
                    principalTable: "CotizacionesPricing",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_CotizacionesPricing_Numero",
            table: "CotizacionesPricing",
            column: "Numero",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_CotizacionesPricing_UsuarioId",
            table: "CotizacionesPricing",
            column: "UsuarioId");

        migrationBuilder.CreateIndex(
            name: "IX_CotizacionPricingDetalles_CotizacionPricingId",
            table: "CotizacionPricingDetalles",
            column: "CotizacionPricingId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "CotizacionPricingDetalles");
        migrationBuilder.DropTable(name: "CotizacionesPricing");
    }
}
