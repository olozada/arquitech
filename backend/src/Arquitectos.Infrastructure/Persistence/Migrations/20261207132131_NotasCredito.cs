using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NotasCredito : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ReemplazadaPorFacturaId",
                table: "Facturas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "SoporteRechazo",
                table: "Facturas",
                type: "tinyint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NotasCredito",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FacturaId = table.Column<int>(type: "int", nullable: false),
                    ProveedorId = table.Column<int>(type: "int", nullable: false),
                    Numero = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    Cufe = table.Column<string>(type: "nvarchar(96)", maxLength: 96, nullable: true),
                    Origen = table.Column<int>(type: "int", nullable: false),
                    Subtotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Iva = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Total = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    FechaRegistro = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    UsuarioRegistroId = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotasCredito", x => x.Id);
                    table.ForeignKey(
                        name: "FK_NotasCredito_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NotasCredito_Usuarios_UsuarioRegistroId",
                        column: x => x.UsuarioRegistroId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NotaCreditoDetalles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    NotaCreditoId = table.Column<int>(type: "int", nullable: false),
                    FacturaDetalleId = table.Column<int>(type: "int", nullable: false),
                    Cantidad = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotaCreditoDetalles", x => x.Id);
                    table.CheckConstraint("CK_NotaCreditoDetalles_Cantidad", "[Cantidad] >= 0");
                    table.CheckConstraint("CK_NotaCreditoDetalles_Valor", "[Valor] >= 0");
                    table.ForeignKey(
                        name: "FK_NotaCreditoDetalles_FacturaDetalles_FacturaDetalleId",
                        column: x => x.FacturaDetalleId,
                        principalTable: "FacturaDetalles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_NotaCreditoDetalles_NotasCredito_NotaCreditoId",
                        column: x => x.NotaCreditoId,
                        principalTable: "NotasCredito",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_ReemplazadaPorFacturaId",
                table: "Facturas",
                column: "ReemplazadaPorFacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_NotaCreditoDetalles_FacturaDetalleId",
                table: "NotaCreditoDetalles",
                column: "FacturaDetalleId");

            migrationBuilder.CreateIndex(
                name: "IX_NotaCreditoDetalles_NotaCreditoId_FacturaDetalleId",
                table: "NotaCreditoDetalles",
                columns: new[] { "NotaCreditoId", "FacturaDetalleId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotasCredito_Cufe",
                table: "NotasCredito",
                column: "Cufe",
                unique: true,
                filter: "[Cufe] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NotasCredito_FacturaId",
                table: "NotasCredito",
                column: "FacturaId");

            migrationBuilder.CreateIndex(
                name: "IX_NotasCredito_Proveedor_Numero",
                table: "NotasCredito",
                columns: new[] { "ProveedorId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotasCredito_UsuarioRegistroId",
                table: "NotasCredito",
                column: "UsuarioRegistroId");

            migrationBuilder.AddForeignKey(
                name: "FK_Facturas_Facturas_ReemplazadaPorFacturaId",
                table: "Facturas",
                column: "ReemplazadaPorFacturaId",
                principalTable: "Facturas",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(
                """
                UPDATE Facturas
                SET SoporteRechazo = 1
                WHERE Estado = 5 AND SoporteRechazo IS NULL
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Facturas_Facturas_ReemplazadaPorFacturaId",
                table: "Facturas");

            migrationBuilder.DropTable(
                name: "NotaCreditoDetalles");

            migrationBuilder.DropTable(
                name: "NotasCredito");

            migrationBuilder.DropIndex(
                name: "IX_Facturas_ReemplazadaPorFacturaId",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "ReemplazadaPorFacturaId",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "SoporteRechazo",
                table: "Facturas");
        }
    }
}
