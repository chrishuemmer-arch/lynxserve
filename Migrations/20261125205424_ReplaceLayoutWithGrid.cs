using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LynxServe.Migrations
{
    /// <inheritdoc />
    public partial class ReplaceLayoutWithGrid : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TableLayoutJson",
                table: "AdminSettings");

            migrationBuilder.AddColumn<int>(
                name: "TableColumns",
                table: "AdminSettings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TableCount",
                table: "AdminSettings",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TableColumns",
                table: "AdminSettings");

            migrationBuilder.DropColumn(
                name: "TableCount",
                table: "AdminSettings");

            migrationBuilder.AddColumn<string>(
                name: "TableLayoutJson",
                table: "AdminSettings",
                type: "TEXT",
                nullable: true);
        }
    }
}
