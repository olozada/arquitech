using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ActaEtapas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ComentarioDevolucion",
                table: "Actas",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<byte>(
                name: "Etapa",
                table: "Actas",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)1);

            migrationBuilder.Sql(
                """
                UPDATE Actas SET Etapa = 4 WHERE Cerrada = 1;
                """);

            migrationBuilder.DropColumn(
                name: "Cerrada",
                table: "Actas");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Cerrada",
                table: "Actas",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                """
                UPDATE Actas SET Cerrada = 1 WHERE Etapa = 4;
                """);

            migrationBuilder.DropColumn(
                name: "ComentarioDevolucion",
                table: "Actas");

            migrationBuilder.DropColumn(
                name: "Etapa",
                table: "Actas");
        }
    }
}
