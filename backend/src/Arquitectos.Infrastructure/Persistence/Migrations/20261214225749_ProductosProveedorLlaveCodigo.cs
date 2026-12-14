using Arquitectos.Infrastructure.ProveedorMateriales;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductosProveedorLlaveCodigo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 27, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 33, 1 });

            migrationBuilder.DropIndex(
                name: "IX_ProveedorMateriales_ProveedorId_CodigoProveedor",
                table: "ProveedorMateriales");

            migrationBuilder.Sql(ProductosProveedorLlave.Script);

            migrationBuilder.CreateIndex(
                name: "UX_ProveedorMateriales_Proveedor_CodigoProveedor",
                table: "ProveedorMateriales",
                columns: new[] { "ProveedorId", "CodigoProveedor" },
                unique: true,
                filter: "[CodigoProveedor] IS NOT NULL");

            migrationBuilder.AddColumn<int>(
                name: "Unificados",
                table: "ListasPrecioProveedor",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 10,
                columns: new[] { "Descripcion", "Url" },
                values: new object[] { "Productos por proveedor", "/admin/productos-proveedor" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Unificados",
                table: "ListasPrecioProveedor");

            migrationBuilder.RenameIndex(
                name: "UX_ProveedorMateriales_Proveedor_CodigoProveedor",
                table: "ProveedorMateriales",
                newName: "IX_ProveedorMateriales_ProveedorId_CodigoProveedor");

            migrationBuilder.InsertData(
                table: "MenuOpcionTipoUsuario",
                columns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                values: new object[,]
                {
                    { 27, 1 },
                    { 33, 1 }
                });

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 10,
                columns: new[] { "Descripcion", "Url" },
                values: new object[] { "Materiales por proveedor", "/admin/proveedores-materiales" });
        }
    }
}
