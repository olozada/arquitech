using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Compras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Activo",
                table: "ProveedorMateriales",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "CodigoProveedor",
                table: "ProveedorMateriales",
                type: "nvarchar(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FechaPrecio",
                table: "ProveedorMateriales",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "AprobadaEn",
                table: "Facturas",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AprobadaPorId",
                table: "Facturas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Cufe",
                table: "Facturas",
                type: "nvarchar(96)",
                maxLength: 96,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Estado",
                table: "Facturas",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "FacturaElectronicaRef",
                table: "Facturas",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Iva",
                table: "Facturas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "JustificacionAprobacion",
                table: "Facturas",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Origen",
                table: "Facturas",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<decimal>(
                name: "Subtotal",
                table: "Facturas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "ToleranciaAplicada",
                table: "Facturas",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Total",
                table: "Facturas",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "DiferenciaCantidad",
                table: "FacturaDetalles",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiferenciaPrecio",
                table: "FacturaDetalles",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OrdenCompraDetalleId",
                table: "FacturaDetalles",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResultadoCruce",
                table: "FacturaDetalles",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ListasPrecioProveedor",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProveedorId = table.Column<int>(type: "int", nullable: false),
                    VigenteDesde = table.Column<DateOnly>(type: "date", nullable: false),
                    Archivo = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: false),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    FechaRegistro = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProductosNuevos = table.Column<int>(type: "int", nullable: false),
                    PreciosCambiados = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListasPrecioProveedor", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ListasPrecioProveedor_Proveedores_ProveedorId",
                        column: x => x.ProveedorId,
                        principalTable: "Proveedores",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OrdenesCompra",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Numero = table.Column<int>(type: "int", nullable: false),
                    ProveedorId = table.Column<int>(type: "int", nullable: false),
                    ConstruccionId = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    FechaEntrega = table.Column<DateOnly>(type: "date", nullable: true),
                    LugarEntrega = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Observacion = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Estado = table.Column<int>(type: "int", nullable: false),
                    EmitidaEn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EmitidaPorId = table.Column<int>(type: "int", nullable: true),
                    MotivoAnulacion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false),
                    FechaRegistro = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UsuarioRegistroId = table.Column<int>(type: "int", nullable: true),
                    ModificadaEn = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdenesCompra", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrdenesCompra_Construcciones_ConstruccionId",
                        column: x => x.ConstruccionId,
                        principalTable: "Construcciones",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrdenesCompra_Proveedores_ProveedorId",
                        column: x => x.ProveedorId,
                        principalTable: "Proveedores",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "ParametroCompras",
                columns: table => new
                {
                    Clave = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    Descripcion = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ModificadoPorId = table.Column<int>(type: "int", nullable: true),
                    ModificadoEn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParametroCompras", x => x.Clave);
                });

            migrationBuilder.CreateTable(
                name: "UsuarioConstrucciones",
                columns: table => new
                {
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    ConstruccionId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsuarioConstrucciones", x => new { x.UsuarioId, x.ConstruccionId });
                    table.ForeignKey(
                        name: "FK_UsuarioConstrucciones_Construcciones_ConstruccionId",
                        column: x => x.ConstruccionId,
                        principalTable: "Construcciones",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_UsuarioConstrucciones_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ProveedorMaterialHistorial",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ProveedorId = table.Column<int>(type: "int", nullable: false),
                    InsumoId = table.Column<int>(type: "int", nullable: false),
                    PrecioAnterior = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PrecioNuevo = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ListaPrecioProveedorId = table.Column<int>(type: "int", nullable: false),
                    Fecha = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProveedorMaterialHistorial", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProveedorMaterialHistorial_ListasPrecioProveedor_ListaPrecioProveedorId",
                        column: x => x.ListaPrecioProveedorId,
                        principalTable: "ListasPrecioProveedor",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "FacturaOrdenesCompra",
                columns: table => new
                {
                    FacturaId = table.Column<int>(type: "int", nullable: false),
                    OrdenCompraId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacturaOrdenesCompra", x => new { x.FacturaId, x.OrdenCompraId });
                    table.ForeignKey(
                        name: "FK_FacturaOrdenesCompra_Facturas_FacturaId",
                        column: x => x.FacturaId,
                        principalTable: "Facturas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_FacturaOrdenesCompra_OrdenesCompra_OrdenCompraId",
                        column: x => x.OrdenCompraId,
                        principalTable: "OrdenesCompra",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "OrdenCompraDetalles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrdenCompraId = table.Column<int>(type: "int", nullable: false),
                    ConstruccionId = table.Column<int>(type: "int", nullable: false),
                    InsumoId = table.Column<int>(type: "int", nullable: false),
                    UnidadMedidaId = table.Column<int>(type: "int", nullable: true),
                    Cantidad = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    PrecioPactado = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    PrecioLista = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    MotivoPrecio = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    PresupuestoItemId = table.Column<int>(type: "int", nullable: true),
                    Descripcion = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Subtotal = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrdenCompraDetalles", x => x.Id);
                    table.CheckConstraint("CK_OrdenCompraDetalles_Cantidad", "[Cantidad] > 0");
                    table.CheckConstraint("CK_OrdenCompraDetalles_Precio", "[PrecioPactado] >= 0");
                    table.ForeignKey(
                        name: "FK_OrdenCompraDetalles_Construcciones_ConstruccionId",
                        column: x => x.ConstruccionId,
                        principalTable: "Construcciones",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrdenCompraDetalles_Insumos_InsumoId",
                        column: x => x.InsumoId,
                        principalTable: "Insumos",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrdenCompraDetalles_OrdenesCompra_OrdenCompraId",
                        column: x => x.OrdenCompraId,
                        principalTable: "OrdenesCompra",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrdenCompraDetalles_PresupuestoItems_PresupuestoItemId",
                        column: x => x.PresupuestoItemId,
                        principalTable: "PresupuestoItems",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_OrdenCompraDetalles_UnidadesMedida_UnidadMedidaId",
                        column: x => x.UnidadMedidaId,
                        principalTable: "UnidadesMedida",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Recepciones",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrdenCompraId = table.Column<int>(type: "int", nullable: false),
                    TipoSoporte = table.Column<int>(type: "int", nullable: false),
                    NumeroSoporte = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    FechaSoporte = table.Column<DateOnly>(type: "date", nullable: false),
                    Adjunto = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    Observacion = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    UsuarioId = table.Column<int>(type: "int", nullable: false),
                    FechaRegistro = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IdCliente = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AjustaRecepcionId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Recepciones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Recepciones_OrdenesCompra_OrdenCompraId",
                        column: x => x.OrdenCompraId,
                        principalTable: "OrdenesCompra",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Recepciones_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "RecepcionDetalles",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RecepcionId = table.Column<int>(type: "int", nullable: false),
                    OrdenCompraDetalleId = table.Column<int>(type: "int", nullable: true),
                    InsumoId = table.Column<int>(type: "int", nullable: false),
                    CantidadConforme = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    CantidadRechazada = table.Column<decimal>(type: "decimal(18,4)", precision: 18, scale: 4, nullable: false),
                    MotivoRechazo = table.Column<int>(type: "int", nullable: false),
                    Observacion = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RecepcionDetalles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RecepcionDetalles_Insumos_InsumoId",
                        column: x => x.InsumoId,
                        principalTable: "Insumos",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RecepcionDetalles_OrdenCompraDetalles_OrdenCompraDetalleId",
                        column: x => x.OrdenCompraDetalleId,
                        principalTable: "OrdenCompraDetalles",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_RecepcionDetalles_Recepciones_RecepcionId",
                        column: x => x.RecepcionId,
                        principalTable: "Recepciones",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 13,
                column: "Orden",
                value: 5);

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 18,
                column: "Orden",
                value: 6);

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 24,
                column: "Orden",
                value: 4);

            migrationBuilder.InsertData(
                table: "MenuOpciones",
                columns: new[] { "Id", "Descripcion", "Icono", "Orden", "PadreId", "Url" },
                values: new object[,]
                {
                    { 28, "Compras", "shopping-cart", 3, null, null },
                    { 32, "Parámetros de compras", "sliders-horizontal", 12, 1, "/admin/parametros-compras" },
                    { 33, "Listas de precios", "list-ordered", 9, 1, "/admin/listas-precio" }
                });

            migrationBuilder.InsertData(
                table: "ParametroCompras",
                columns: new[] { "Clave", "Descripcion", "ModificadoEn", "ModificadoPorId", "Valor" },
                values: new object[,]
                {
                    { "DiasOcSinRecibir", "Días para alertar una orden emitida sin recepción", null, null, 15m },
                    { "DiasRecibidoSinFacturar", "Días para alertar material recibido sin facturar", null, null, 30m },
                    { "ToleranciaPrecioLinea", "Porcentaje de diferencia permitido entre el precio facturado y el pactado, por línea", null, null, 0m },
                    { "ToleranciaRedondeo", "Pesos de diferencia permitidos en el subtotal y el total del documento", null, null, 100m }
                });

            migrationBuilder.InsertData(
                table: "TiposUsuario",
                columns: new[] { "Id", "Nombre" },
                values: new object[] { 5, "Almacenista" });

            migrationBuilder.InsertData(
                table: "MenuOpcionTipoUsuario",
                columns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                values: new object[,]
                {
                    { 16, 5 },
                    { 28, 1 },
                    { 28, 2 },
                    { 28, 4 },
                    { 28, 5 },
                    { 32, 1 },
                    { 33, 1 }
                });

            migrationBuilder.InsertData(
                table: "MenuOpciones",
                columns: new[] { "Id", "Descripcion", "Icono", "Orden", "PadreId", "Url" },
                values: new object[,]
                {
                    { 29, "Órdenes de compra", "clipboard-list", 1, 28, "/compras/ordenes" },
                    { 30, "Recepciones", "package-check", 2, 28, "/compras/recepciones" },
                    { 31, "Facturas electrónicas", "file-down", 3, 28, "/compras/facturas-electronicas" }
                });

            migrationBuilder.InsertData(
                table: "MenuOpcionTipoUsuario",
                columns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                values: new object[,]
                {
                    { 29, 1 },
                    { 29, 2 },
                    { 29, 4 },
                    { 30, 1 },
                    { 30, 5 },
                    { 31, 1 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProveedorMateriales_ProveedorId_CodigoProveedor",
                table: "ProveedorMateriales",
                columns: new[] { "ProveedorId", "CodigoProveedor" },
                unique: true,
                filter: "[CodigoProveedor] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Facturas_Cufe",
                table: "Facturas",
                column: "Cufe",
                unique: true,
                filter: "[Cufe] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_FacturaDetalles_OrdenCompraDetalleId",
                table: "FacturaDetalles",
                column: "OrdenCompraDetalleId");

            migrationBuilder.CreateIndex(
                name: "IX_FacturaOrdenesCompra_OrdenCompraId",
                table: "FacturaOrdenesCompra",
                column: "OrdenCompraId");

            migrationBuilder.CreateIndex(
                name: "IX_ListasPrecioProveedor_ProveedorId",
                table: "ListasPrecioProveedor",
                column: "ProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenCompraDetalles_ConstruccionId",
                table: "OrdenCompraDetalles",
                column: "ConstruccionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenCompraDetalles_InsumoId",
                table: "OrdenCompraDetalles",
                column: "InsumoId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenCompraDetalles_OrdenCompraId",
                table: "OrdenCompraDetalles",
                column: "OrdenCompraId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenCompraDetalles_PresupuestoItemId",
                table: "OrdenCompraDetalles",
                column: "PresupuestoItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenCompraDetalles_UnidadMedidaId",
                table: "OrdenCompraDetalles",
                column: "UnidadMedidaId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesCompra_ConstruccionId",
                table: "OrdenesCompra",
                column: "ConstruccionId");

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesCompra_Numero",
                table: "OrdenesCompra",
                column: "Numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrdenesCompra_ProveedorId",
                table: "OrdenesCompra",
                column: "ProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_ProveedorMaterialHistorial_ListaPrecioProveedorId",
                table: "ProveedorMaterialHistorial",
                column: "ListaPrecioProveedorId");

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionDetalles_InsumoId",
                table: "RecepcionDetalles",
                column: "InsumoId");

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionDetalles_OrdenCompraDetalleId",
                table: "RecepcionDetalles",
                column: "OrdenCompraDetalleId");

            migrationBuilder.CreateIndex(
                name: "IX_RecepcionDetalles_RecepcionId",
                table: "RecepcionDetalles",
                column: "RecepcionId");

            migrationBuilder.CreateIndex(
                name: "IX_Recepciones_IdCliente",
                table: "Recepciones",
                column: "IdCliente",
                unique: true,
                filter: "[IdCliente] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Recepciones_OrdenCompraId",
                table: "Recepciones",
                column: "OrdenCompraId");

            migrationBuilder.CreateIndex(
                name: "IX_Recepciones_UsuarioId",
                table: "Recepciones",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_UsuarioConstrucciones_ConstruccionId",
                table: "UsuarioConstrucciones",
                column: "ConstruccionId");

            migrationBuilder.AddForeignKey(
                name: "FK_FacturaDetalles_OrdenCompraDetalles_OrdenCompraDetalleId",
                table: "FacturaDetalles",
                column: "OrdenCompraDetalleId",
                principalTable: "OrdenCompraDetalles",
                principalColumn: "Id");

            migrationBuilder.Sql("""
                IF NOT EXISTS (SELECT 1 FROM sys.sequences WHERE name = 'OrdenCompraNumero' AND schema_id = SCHEMA_ID('dbo'))
                    CREATE SEQUENCE dbo.OrdenCompraNumero AS int START WITH 1 INCREMENT BY 1;

                UPDATE f
                SET Origen = 1,
                    Estado = 4,
                    Iva = 0,
                    Subtotal = ISNULL(t.Suma, 0),
                    Total = ISNULL(t.Suma, 0)
                FROM Facturas f
                LEFT JOIN (
                    SELECT FacturaId, SUM(Subtotal) AS Suma
                    FROM FacturaDetalles
                    GROUP BY FacturaId
                ) t ON t.FacturaId = f.Id
                WHERE f.Estado = 1 AND f.AprobadaEn IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FacturaDetalles_OrdenCompraDetalles_OrdenCompraDetalleId",
                table: "FacturaDetalles");

            migrationBuilder.DropTable(
                name: "FacturaOrdenesCompra");

            migrationBuilder.DropTable(
                name: "ParametroCompras");

            migrationBuilder.DropTable(
                name: "ProveedorMaterialHistorial");

            migrationBuilder.DropTable(
                name: "RecepcionDetalles");

            migrationBuilder.DropTable(
                name: "UsuarioConstrucciones");

            migrationBuilder.DropTable(
                name: "ListasPrecioProveedor");

            migrationBuilder.DropTable(
                name: "OrdenCompraDetalles");

            migrationBuilder.DropTable(
                name: "Recepciones");

            migrationBuilder.DropTable(
                name: "OrdenesCompra");

            migrationBuilder.DropIndex(
                name: "IX_ProveedorMateriales_ProveedorId_CodigoProveedor",
                table: "ProveedorMateriales");

            migrationBuilder.DropIndex(
                name: "IX_Facturas_Cufe",
                table: "Facturas");

            migrationBuilder.DropIndex(
                name: "IX_FacturaDetalles_OrdenCompraDetalleId",
                table: "FacturaDetalles");

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 16, 5 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 28, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 28, 2 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 28, 4 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 28, 5 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 29, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 29, 2 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 29, 4 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 30, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 30, 5 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 31, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 32, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpcionTipoUsuario",
                keyColumns: new[] { "MenuOpcionId", "TipoUsuarioId" },
                keyValues: new object[] { 33, 1 });

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 29);

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 30);

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 31);

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 32);

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 33);

            migrationBuilder.DeleteData(
                table: "TiposUsuario",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 28);

            migrationBuilder.DropColumn(
                name: "Activo",
                table: "ProveedorMateriales");

            migrationBuilder.DropColumn(
                name: "CodigoProveedor",
                table: "ProveedorMateriales");

            migrationBuilder.DropColumn(
                name: "FechaPrecio",
                table: "ProveedorMateriales");

            migrationBuilder.DropColumn(
                name: "AprobadaEn",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "AprobadaPorId",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "Cufe",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "Estado",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "FacturaElectronicaRef",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "Iva",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "JustificacionAprobacion",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "Origen",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "Subtotal",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "ToleranciaAplicada",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "Total",
                table: "Facturas");

            migrationBuilder.DropColumn(
                name: "DiferenciaCantidad",
                table: "FacturaDetalles");

            migrationBuilder.DropColumn(
                name: "DiferenciaPrecio",
                table: "FacturaDetalles");

            migrationBuilder.DropColumn(
                name: "OrdenCompraDetalleId",
                table: "FacturaDetalles");

            migrationBuilder.DropColumn(
                name: "ResultadoCruce",
                table: "FacturaDetalles");

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 13,
                column: "Orden",
                value: 4);

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 18,
                column: "Orden",
                value: 5);

            migrationBuilder.UpdateData(
                table: "MenuOpciones",
                keyColumn: "Id",
                keyValue: 24,
                column: "Orden",
                value: 3);
        }
    }
}
