using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AquaNepal.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerPhoneNormalization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PhoneNormalized",
                table: "Customers",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_Customers_PhoneNormalized",
                table: "Customers",
                column: "PhoneNormalized");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Customers_PhoneNormalized",
                table: "Customers");

            migrationBuilder.DropColumn(
                name: "PhoneNormalized",
                table: "Customers");
        }
    }
}
