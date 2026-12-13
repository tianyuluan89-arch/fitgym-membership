using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FitGym.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkoutClassStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "WorkoutClasses",
                type: "TEXT",
                maxLength: 20,
                nullable: false,
                // The five seeded classes predate the column; they are all still scheduled.
                defaultValue: "Scheduled");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Status",
                table: "WorkoutClasses");
        }
    }
}
