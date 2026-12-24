using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MiniCrm.Migrations
{
    /// <inheritdoc />
    public partial class AddNoteAuthorIp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "AuthoIp",
                table: "Notes",
                newName: "AuthorIp");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "AuthorIp",
                table: "Notes",
                newName: "AuthoIp");
        }
    }
}
