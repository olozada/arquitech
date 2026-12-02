using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Arquitectos.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ArquitectosDbContext))]
[Migration("20261127001500_CargueProductosMenu")]
public class CargueProductosMenu : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE dbo.MenuOpciones
            SET Descripcion = N'Materiales por proveedor'
            WHERE Id = 10;

            IF NOT EXISTS (SELECT 1 FROM dbo.MenuOpciones WHERE Id = 27)
            BEGIN
                SET IDENTITY_INSERT dbo.MenuOpciones ON;
                INSERT INTO dbo.MenuOpciones (Id, PadreId, Descripcion, Url, Icono, Orden)
                VALUES (27, 1, N'Cargue de productos', N'/admin/cargue-productos', N'file-up', 9);
                SET IDENTITY_INSERT dbo.MenuOpciones OFF;
            END

            IF NOT EXISTS (SELECT 1 FROM dbo.MenuOpcionTipoUsuario WHERE MenuOpcionId = 27 AND TipoUsuarioId = 1)
                INSERT INTO dbo.MenuOpcionTipoUsuario (MenuOpcionId, TipoUsuarioId) VALUES (27, 1);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM dbo.MenuOpcionTipoUsuario WHERE MenuOpcionId = 27;
            DELETE FROM dbo.MenuOpciones WHERE Id = 27;
            UPDATE dbo.MenuOpciones
            SET Descripcion = N'Productos por proveedor'
            WHERE Id = 10;
            """);
    }
}
