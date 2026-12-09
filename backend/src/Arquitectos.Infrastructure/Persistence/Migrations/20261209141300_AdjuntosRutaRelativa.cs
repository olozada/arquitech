using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Arquitectos.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AdjuntosRutaRelativa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE dbo.Recepciones
                SET Adjunto = SUBSTRING(Adjunto, CHARINDEX('\datos\', Adjunto) + 7, 4000)
                WHERE Adjunto IS NOT NULL
                  AND CHARINDEX('\datos\', Adjunto) > 0;

                UPDATE dbo.Recepciones
                SET Adjunto = SUBSTRING(Adjunto, CHARINDEX('/datos/', Adjunto) + 7, 4000)
                WHERE Adjunto IS NOT NULL
                  AND CHARINDEX('/datos/', Adjunto) > 0
                  AND CHARINDEX('\datos\', Adjunto) = 0;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {

        }
    }
}
