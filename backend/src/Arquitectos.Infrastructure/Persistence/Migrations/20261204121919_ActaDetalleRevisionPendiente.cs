using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ActaDetalleRevisionPendiente : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<bool>(
                name: "Aprobado",
                table: "ActaDetalles",
                type: "bit",
                nullable: true,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldDefaultValue: true);

            migrationBuilder.Sql("""
                UPDATE detalle
                SET detalle.Aprobado = NULL
                FROM ActaDetalles AS detalle
                INNER JOIN Actas AS acta ON acta.NumeroActa = detalle.NumeroActa
                WHERE acta.Cerrada = 0 AND detalle.Aprobado = 1
                """);

            migrationBuilder.AddColumn<DateTime>(
                name: "RevisadaEn",
                table: "ActaDetalles",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RevisadaPorId",
                table: "ActaDetalles",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ActaDetalles_RevisadaPorId",
                table: "ActaDetalles",
                column: "RevisadaPorId");

            migrationBuilder.AddForeignKey(
                name: "FK_ActaDetalles_Usuarios_RevisadaPorId",
                table: "ActaDetalles",
                column: "RevisadaPorId",
                principalTable: "Usuarios",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ActaDetalles_Usuarios_RevisadaPorId",
                table: "ActaDetalles");

            migrationBuilder.DropIndex(
                name: "IX_ActaDetalles_RevisadaPorId",
                table: "ActaDetalles");

            migrationBuilder.DropColumn(
                name: "RevisadaEn",
                table: "ActaDetalles");

            migrationBuilder.DropColumn(
                name: "RevisadaPorId",
                table: "ActaDetalles");

            migrationBuilder.AlterColumn<bool>(
                name: "Aprobado",
                table: "ActaDetalles",
                type: "bit",
                nullable: false,
                defaultValue: true,
                oldClrType: typeof(bool),
                oldType: "bit",
                oldNullable: true);
        }
    }
}
