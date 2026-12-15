using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASPCoreFirstApp.Migrations.Catalog
{
    /// <inheritdoc />
    public partial class SeedCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [dbo].[Movies] WHERE DATALENGTH([Name]) > 200)
                    THROW 51000, 'Un titre existant depasse 100 caracteres.', 1;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Movies",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.InsertData(
                table: "Genres",
                columns: new[] { "Id", "Name" },
                values: new object[] { new Guid("3f2b8c4e-5a1d-4e7b-9c60-1d2e3f4a5b6c"), "Science-fiction" });

            migrationBuilder.InsertData(
                table: "Movies",
                columns: new[] { "Id", "GenreId", "IsAvailable", "Name" },
                values: new object[] { 1001, new Guid("84ca0bcd-082c-49cb-aa77-ea2f1f5f8285"), true, "Gladiator" });

            // Reclasser uniquement les exemples du TP2 encore dans leur genre initial.
            migrationBuilder.Sql("""
                UPDATE [dbo].[Movies]
                SET [GenreId] = '3f2b8c4e-5a1d-4e7b-9c60-1d2e3f4a5b6c'
                WHERE ([Id] = 1 AND [Name] = N'Inception' AND [GenreId] = '84ca0bcd-082c-49cb-aa77-ea2f1f5f8285')
                   OR ([Id] = 3 AND [Name] = N'Interstellar' AND [GenreId] = '79e6f638-d7e7-4f63-8365-f172cb925381');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE [dbo].[Movies]
                SET [GenreId] = CASE [Id] WHEN 1 THEN '84ca0bcd-082c-49cb-aa77-ea2f1f5f8285'
                                            ELSE '79e6f638-d7e7-4f63-8365-f172cb925381' END
                WHERE [GenreId] = '3f2b8c4e-5a1d-4e7b-9c60-1d2e3f4a5b6c'
                  AND (([Id] = 1 AND [Name] = N'Inception') OR ([Id] = 3 AND [Name] = N'Interstellar'));

                DELETE FROM [dbo].[Movies]
                WHERE [Id] = 1001 AND [Name] = N'Gladiator' AND [IsAvailable] = 1
                  AND [GenreId] = '84ca0bcd-082c-49cb-aa77-ea2f1f5f8285';

                DELETE genre FROM [dbo].[Genres] AS genre
                WHERE genre.[Id] = '3f2b8c4e-5a1d-4e7b-9c60-1d2e3f4a5b6c'
                  AND genre.[Name] = N'Science-fiction'
                  AND NOT EXISTS (SELECT 1 FROM [dbo].[Movies] AS movie WHERE movie.[GenreId] = genre.[Id]);
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Movies",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);
        }
    }
}
