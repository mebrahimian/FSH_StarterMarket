using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class ExtendPortfolioPositionsForFunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "AssetType",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "tinyint",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BondEffectiveInterestRate",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BondExchange",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BondIssueDate",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BondLicenseStatus",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BondMaturityDate",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "nvarchar(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BondNominalInterestRate",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnadjustedMarketPrice",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ValuationAdjustmentPercent",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions",
                type: "decimal(18,6)",
                precision: 18,
                scale: 6,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AssetType",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "BondEffectiveInterestRate",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "BondExchange",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "BondIssueDate",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "BondLicenseStatus",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "BondMaturityDate",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "BondNominalInterestRate",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "UnadjustedMarketPrice",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");

            migrationBuilder.DropColumn(
                name: "ValuationAdjustmentPercent",
                schema: "marketintelligence",
                table: "InvestmentPortfolioPositions");
        }
    }
}
