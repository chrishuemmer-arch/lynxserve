using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LynxServe.Migrations
{
    /// <inheritdoc />
    public partial class AddPrintCustomerReceipt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "PrintCustomerReceipt",
                table: "AdminSettings",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PrintCustomerReceipt",
                table: "AdminSettings");
        }
    }
}
