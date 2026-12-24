using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniCrm.Migrations
{
    /// <inheritdoc />
    public partial class FixImportRunColumnName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ClientErr",
                table: "ImportRuns",
                newName: "ClientsErr");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "ClientsErr",
                table: "ImportRuns",
                newName: "ClientErr");
        }
    }
}
