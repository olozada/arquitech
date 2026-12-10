using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OperacionMovilEstado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "Tipo",
                table: "OperacionesMovil",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30);

            migrationBuilder.AlterColumn<int>(
                name: "NumeroActa",
                table: "OperacionesMovil",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<DateTime>(
                name: "AtendidaEn",
                table: "OperacionesMovil",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AtendidaPorId",
                table: "OperacionesMovil",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Mensaje",
                table: "OperacionesMovil",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NotaAtencion",
                table: "OperacionesMovil",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OrdenCompraId",
                table: "OperacionesMovil",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SolicitudJson",
                table: "OperacionesMovil",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OperacionesMovil_AtendidaPorId",
                table: "OperacionesMovil",
                column: "AtendidaPorId");

            migrationBuilder.CreateIndex(
                name: "IX_OperacionesMovil_Estado_AtendidaEn",
                table: "OperacionesMovil",
                columns: new[] { "Estado", "AtendidaEn" });

            migrationBuilder.AddForeignKey(
                name: "FK_OperacionesMovil_Usuarios_AtendidaPorId",
                table: "OperacionesMovil",
                column: "AtendidaPorId",
                principalTable: "Usuarios",
                principalColumn: "Id");

            migrationBuilder.Sql("""
                UPDATE dbo.OperacionesMovil
                SET Mensaje = LEFT(JSON_VALUE(ResultadoJson, '$.mensaje'), 300)
                WHERE ResultadoJson IS NOT NULL
                  AND Mensaje IS NULL;

                UPDATE dbo.OperacionesMovil
                SET Estado = JSON_VALUE(ResultadoJson, '$.estado')
                WHERE ResultadoJson IS NOT NULL
                  AND JSON_VALUE(ResultadoJson, '$.estado') IS NOT NULL;

                UPDATE dbo.OperacionesMovil
                SET Estado = CASE LOWER(Estado)
                    WHEN 'aplicada' THEN 'Aplicada'
                    WHEN 'rechazada' THEN 'Rechazada'
                    WHEN 'conflicto' THEN 'Conflicto'
                    ELSE Estado
                END;

                UPDATE dbo.OperacionesMovil
                SET NumeroActa = NULL
                WHERE Tipo = 'RegistrarRecepcion' AND NumeroActa = 0;

                UPDATE dbo.OperacionesMovil
                SET OrdenCompraId = TRY_CAST(JSON_VALUE(SolicitudJson, '$.recepcion.ordenCompraId') AS int)
                WHERE SolicitudJson IS NOT NULL
                  AND OrdenCompraId IS NULL;

                IF NOT EXISTS (SELECT 1 FROM dbo.MenuOpciones WHERE Id = 40)
                BEGIN
                    SET IDENTITY_INSERT dbo.MenuOpciones ON;
                    INSERT INTO dbo.MenuOpciones (Id, PadreId, Descripcion, Url, Icono, Orden)
                    VALUES (40, 1, N'Sincronización móvil', N'/admin/sincronizacion-movil', N'smartphone', 13);
                    SET IDENTITY_INSERT dbo.MenuOpciones OFF;
                END

                IF NOT EXISTS (SELECT 1 FROM dbo.MenuOpcionTipoUsuario WHERE MenuOpcionId = 40 AND TipoUsuarioId = 1)
                    INSERT INTO dbo.MenuOpcionTipoUsuario (MenuOpcionId, TipoUsuarioId) VALUES (40, 1);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM dbo.MenuOpcionTipoUsuario WHERE MenuOpcionId = 40;
                DELETE FROM dbo.MenuOpciones WHERE Id = 40;
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_OperacionesMovil_Usuarios_AtendidaPorId",
                table: "OperacionesMovil");

            migrationBuilder.DropIndex(
                name: "IX_OperacionesMovil_AtendidaPorId",
                table: "OperacionesMovil");

            migrationBuilder.DropIndex(
                name: "IX_OperacionesMovil_Estado_AtendidaEn",
                table: "OperacionesMovil");

            migrationBuilder.DropColumn(
                name: "AtendidaEn",
                table: "OperacionesMovil");

            migrationBuilder.DropColumn(
                name: "AtendidaPorId",
                table: "OperacionesMovil");

            migrationBuilder.DropColumn(
                name: "Mensaje",
                table: "OperacionesMovil");

            migrationBuilder.DropColumn(
                name: "NotaAtencion",
                table: "OperacionesMovil");

            migrationBuilder.DropColumn(
                name: "OrdenCompraId",
                table: "OperacionesMovil");

            migrationBuilder.DropColumn(
                name: "SolicitudJson",
                table: "OperacionesMovil");

            migrationBuilder.AlterColumn<string>(
                name: "Tipo",
                table: "OperacionesMovil",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(40)",
                oldMaxLength: 40);

            migrationBuilder.AlterColumn<int>(
                name: "NumeroActa",
                table: "OperacionesMovil",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
