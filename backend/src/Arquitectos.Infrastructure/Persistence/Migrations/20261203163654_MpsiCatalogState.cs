using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MpsiCatalogState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                schema: "mpsi",
                table: "CatalogState",
                type: "rowversion",
                rowVersion: true,
                nullable: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_CatalogState_Unica",
                schema: "mpsi",
                table: "CatalogState",
                sql: "[Id] = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_CatalogState_Unica",
                schema: "mpsi",
                table: "CatalogState");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                schema: "mpsi",
                table: "CatalogState");
        }
    }
}
