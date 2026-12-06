using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LynxServe.Migrations
{
    /// <inheritdoc />
    public partial class AddPrinterSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CounterPrinterIp",
                table: "AdminSettings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CounterPrinterPort",
                table: "AdminSettings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "KitchenPrinterIp",
                table: "AdminSettings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "KitchenPrinterPort",
                table: "AdminSettings",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CounterPrinterIp",
                table: "AdminSettings");

            migrationBuilder.DropColumn(
                name: "CounterPrinterPort",
                table: "AdminSettings");

            migrationBuilder.DropColumn(
                name: "KitchenPrinterIp",
                table: "AdminSettings");

            migrationBuilder.DropColumn(
                name: "KitchenPrinterPort",
                table: "AdminSettings");
        }
    }
}
