using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ASPCoreFirstApp.Migrations.Rental
{
    /// <inheritdoc />
    public partial class SeedRental : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM [rental].[Customers] WHERE DATALENGTH([Name]) > 200)
                    THROW 51001, 'Un nom de client existant depasse 100 caracteres.', 1;
                """);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "rental",
                table: "Customers",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<string>(
                name: "Email",
                schema: "rental",
                table: "Customers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MembershipTypeId",
                schema: "rental",
                table: "Customers",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MembershipTypes",
                schema: "rental",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Name = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    DiscountPercent = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MembershipTypes", x => x.Id);
                });

            migrationBuilder.InsertData(
                schema: "rental",
                table: "MembershipTypes",
                columns: new[] { "Id", "DiscountPercent", "Name" },
                values: new object[,]
                {
                    { 1, 0, "Standard" },
                    { 2, 10, "Premium" },
                    { 3, 20, "Gold" }
                });

            migrationBuilder.Sql("""
                EXEC(N'UPDATE [rental].[Customers]
                       SET [MembershipTypeId] = 1
                       WHERE [MembershipTypeId] IS NULL');
                """);

            migrationBuilder.AlterColumn<int>(
                name: "MembershipTypeId",
                schema: "rental",
                table: "Customers",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.InsertData(
                schema: "rental",
                table: "Customers",
                columns: new[] { "Id", "Email", "MembershipTypeId", "Name" },
                values: new object[,]
                {
                    { 1001, "amal@example.com", 2, "Amal Ben Salah" },
                    { 1002, "youssef@example.com", 1, "Youssef Trabelsi" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Customers_MembershipTypeId",
                schema: "rental",
                table: "Customers",
                column: "MembershipTypeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Customers_MembershipTypes_MembershipTypeId",
                schema: "rental",
                table: "Customers",
                column: "MembershipTypeId",
                principalSchema: "rental",
                principalTable: "MembershipTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Customers_MembershipTypes_MembershipTypeId",
                schema: "rental",
                table: "Customers");

            migrationBuilder.DropTable(
                name: "MembershipTypes",
                schema: "rental");

            migrationBuilder.DropIndex(
                name: "IX_Customers_MembershipTypeId",
                schema: "rental",
                table: "Customers");

            migrationBuilder.DeleteData(
                schema: "rental",
                table: "Customers",
                keyColumn: "Id",
                keyValue: 1001);

            migrationBuilder.DeleteData(
                schema: "rental",
                table: "Customers",
                keyColumn: "Id",
                keyValue: 1002);

            migrationBuilder.DropColumn(
                name: "Email",
                schema: "rental",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "MembershipTypeId",
                schema: "rental",
                table: "Customers");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                schema: "rental",
                table: "Customers",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);
        }
    }
}
