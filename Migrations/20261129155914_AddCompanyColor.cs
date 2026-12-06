using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LynxServe.Migrations
{
    /// <inheritdoc />
    public partial class AddCompanyColor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CompanyColor",
                table: "AdminSettings",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CompanyColor",
                table: "AdminSettings");
        }
    }
}
