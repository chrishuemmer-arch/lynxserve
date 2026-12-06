using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LynxServe.Migrations
{
    /// <inheritdoc />
    public partial class AddTableOwnerOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "RestrictTableCloseToOwner",
                table: "AdminSettings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ShowTableOwnerColor",
                table: "AdminSettings",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RestrictTableCloseToOwner",
                table: "AdminSettings");

            migrationBuilder.DropColumn(
                name: "ShowTableOwnerColor",
                table: "AdminSettings");
        }
    }
}
