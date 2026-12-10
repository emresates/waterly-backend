using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Waterly.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddDrinkTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DrinkType",
                table: "WaterIntakes",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Water");

            migrationBuilder.AddColumn<int>(
                name: "VolumeMl",
                table: "WaterIntakes",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // Every existing intake is plain water, so what was drunk equals its water effect.
            migrationBuilder.Sql("UPDATE \"WaterIntakes\" SET \"VolumeMl\" = \"AmountMl\";");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DrinkType",
                table: "WaterIntakes");

            migrationBuilder.DropColumn(
                name: "VolumeMl",
                table: "WaterIntakes");
        }
    }
}
