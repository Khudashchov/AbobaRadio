using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AbobaRadio.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlayPosition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Position",
                table: "Plays",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Position",
                table: "Plays");
        }
    }
}
