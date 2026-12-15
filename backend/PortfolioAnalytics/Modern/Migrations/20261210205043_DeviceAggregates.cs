using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PortfolioAnalytics.Modern.Migrations
{
    /// <inheritdoc />
    public partial class DeviceAggregates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DevicesJson",
                schema: "portfolio_v2",
                table: "DayMetrics",
                type: "jsonb",
                nullable: false,
                defaultValue: "{}");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DevicesJson",
                schema: "portfolio_v2",
                table: "DayMetrics");
        }
    }
}
