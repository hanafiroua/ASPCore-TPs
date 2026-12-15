using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASPCoreFirstApp.Migrations.Catalog;

public partial class CatalogV2 : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>("NextId", "Genres", nullable: true);
        migrationBuilder.AddColumn<Guid>("NextGenreId", "Movies", nullable: true);

        migrationBuilder.Sql("""
            EXEC(N'
                UPDATE [dbo].[Genres]
                SET [NextId] = CASE [Id]
                    WHEN 1 THEN CONVERT(uniqueidentifier, ''84ca0bcd-082c-49cb-aa77-ea2f1f5f8285'')
                    WHEN 2 THEN CONVERT(uniqueidentifier, ''79e6f638-d7e7-4f63-8365-f172cb925381'')
                    WHEN 3 THEN CONVERT(uniqueidentifier, ''da7fa27c-c263-4ffe-a904-d382630e5ece'')
                    ELSE NEWID()
                END;
                UPDATE movie
                SET [NextGenreId] = genre.[NextId]
                FROM [dbo].[Movies] AS movie
                JOIN [dbo].[Genres] AS genre ON genre.[Id] = movie.[GenreId];
            ');
            """);

        migrationBuilder.AlterColumn<Guid>("NextId", "Genres", nullable: false,
            oldClrType: typeof(Guid), oldNullable: true);
        migrationBuilder.AlterColumn<Guid>("NextGenreId", "Movies", nullable: false,
            oldClrType: typeof(Guid), oldNullable: true);

        DropGenreKeys(migrationBuilder);
        migrationBuilder.RenameColumn("Id", "Genres", "LegacyId");
        migrationBuilder.RenameColumn("NextId", "Genres", "Id");
        migrationBuilder.DropColumn("GenreId", "Movies");
        migrationBuilder.RenameColumn("NextGenreId", "Movies", "GenreId");
        AddGenreKeys(migrationBuilder);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>("PreviousGenreId", "Movies", nullable: true);
        migrationBuilder.Sql("""
            EXEC(N'
                UPDATE movie
                SET [PreviousGenreId] = genre.[LegacyId]
                FROM [dbo].[Movies] AS movie
                JOIN [dbo].[Genres] AS genre ON genre.[Id] = movie.[GenreId];
            ');
            """);
        migrationBuilder.AlterColumn<int>("PreviousGenreId", "Movies", nullable: false,
            oldClrType: typeof(int), oldNullable: true);

        DropGenreKeys(migrationBuilder);
        migrationBuilder.DropColumn("Id", "Genres");
        migrationBuilder.RenameColumn("LegacyId", "Genres", "Id");
        migrationBuilder.DropColumn("GenreId", "Movies");
        migrationBuilder.RenameColumn("PreviousGenreId", "Movies", "GenreId");
        AddGenreKeys(migrationBuilder);
    }

    private static void DropGenreKeys(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_Movies_Genres_GenreId", "Movies");
        migrationBuilder.DropIndex("IX_Movies_GenreId", "Movies");
        migrationBuilder.DropPrimaryKey("PK_Genres", "Genres");
    }

    private static void AddGenreKeys(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddPrimaryKey("PK_Genres", "Genres", "Id");
        migrationBuilder.CreateIndex("IX_Movies_GenreId", "Movies", "GenreId");
        migrationBuilder.AddForeignKey("FK_Movies_Genres_GenreId", "Movies", "GenreId",
            principalTable: "Genres", principalColumn: "Id", onDelete: ReferentialAction.Restrict);
    }
}

