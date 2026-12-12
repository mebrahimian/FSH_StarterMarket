using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class AddCapitalToPortfolioOwnershipSnapshot : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CurrentRegisteredCapitalMillionRial",
                schema: "marketintelligence",
                table: "PortfolioOwnershipMonthlySnapshots",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CurrentUnregisteredCapitalMillionRial",
                schema: "marketintelligence",
                table: "PortfolioOwnershipMonthlySnapshots",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CurrentRegisteredCapitalMillionRial",
                schema: "marketintelligence",
                table: "PortfolioOwnershipMonthlySnapshots");

            migrationBuilder.DropColumn(
                name: "CurrentUnregisteredCapitalMillionRial",
                schema: "marketintelligence",
                table: "PortfolioOwnershipMonthlySnapshots");
        }
    }
}
