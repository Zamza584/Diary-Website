using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NoteKeeping.Migrations
{
    public partial class AddNotebookTheme : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Theme",
                table: "Notebooks",
                type: "text",
                nullable: false,
                defaultValue: "default");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Theme",
                table: "Notebooks");
        }
    }
}
