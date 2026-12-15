using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class AddFundPortfolioSupport : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "AssetWeightPercent",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(18,10)",
                precision: 18,
                scale: 10,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BeginningNetSaleValue",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BuyCost",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BuyQuantity",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EndingNetSaleValue",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SellAmount",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SellQuantity",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AssetWeightPercent",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "BeginningNetSaleValue",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "BuyCost",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "BuyQuantity",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "EndingNetSaleValue",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "SellAmount",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "SellQuantity",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");
        }
    }
}
