using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ASPCoreFirstApp.Migrations.Rental
{
    /// <inheritdoc />
    public partial class LinkIdentityCustomers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "IdentityUserId",
                schema: "rental",
                table: "Customers",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Customers_IdentityUserId",
                schema: "rental",
                table: "Customers",
                column: "IdentityUserId",
                unique: true,
                filter: "[IdentityUserId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Customers_IdentityUserId",
                schema: "rental",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "IdentityUserId",
                schema: "rental",
                table: "Customers");
        }
    }
}
