using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AbobaRadio.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlayQueued : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Queued",
                table: "Plays",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Queued",
                table: "Plays");
        }
    }
}
