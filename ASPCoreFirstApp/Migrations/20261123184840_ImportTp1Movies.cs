using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASPCoreFirstApp.Migrations
{
    /// <inheritdoc />
    public partial class ImportTp1Movies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Movies",
                columns: new[] { "Id", "Name" },
                values: new object[,]
                {
                    { 1, "Inception" },
                    { 2, "The Matrix" },
                    { 3, "Interstellar" },
                    { 4, "Blade Runner 2049" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Un film modifié depuis l'import appartient désormais au catalogue.
            migrationBuilder.Sql("""
                DELETE FROM [dbo].[Movies]
                WHERE ([Id] = 1 AND [Name] = N'Inception')
                   OR ([Id] = 2 AND [Name] = N'The Matrix')
                   OR ([Id] = 3 AND [Name] = N'Interstellar')
                   OR ([Id] = 4 AND [Name] = N'Blade Runner 2049');
                """);
        }
    }
}
