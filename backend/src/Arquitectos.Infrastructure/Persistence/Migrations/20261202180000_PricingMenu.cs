using Arquitectos.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Arquitectos.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ArquitectosDbContext))]
[Migration("20261202180000_PricingMenu")]
public class PricingMenu : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF NOT EXISTS (SELECT 1 FROM dbo.MenuOpciones WHERE Id = 34)
            BEGIN
                SET IDENTITY_INSERT dbo.MenuOpciones ON;
                INSERT INTO dbo.MenuOpciones (Id, PadreId, Descripcion, Url, Icono, Orden)
                VALUES (34, 28, N'Pricing', N'/compras/pricing', N'tags', 4);
                SET IDENTITY_INSERT dbo.MenuOpciones OFF;
            END

            IF NOT EXISTS (SELECT 1 FROM dbo.MenuOpcionTipoUsuario WHERE MenuOpcionId = 34 AND TipoUsuarioId = 1)
                INSERT INTO dbo.MenuOpcionTipoUsuario (MenuOpcionId, TipoUsuarioId) VALUES (34, 1);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM dbo.MenuOpcionTipoUsuario WHERE MenuOpcionId = 34;
            DELETE FROM dbo.MenuOpciones WHERE Id = 34;
            """);
    }
}
