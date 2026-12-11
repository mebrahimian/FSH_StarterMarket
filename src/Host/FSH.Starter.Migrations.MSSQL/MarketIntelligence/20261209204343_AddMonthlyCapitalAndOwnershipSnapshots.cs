using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class AddMonthlyCapitalAndOwnershipSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "RegisteredCapitalMillionRial",
                schema: "marketintelligence",
                table: "MonthlyActivitySummaries",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "UnregisteredCapitalMillionRial",
                schema: "marketintelligence",
                table: "MonthlyActivitySummaries",
                type: "decimal(28,6)",
                precision: 28,
                scale: 6,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PortfolioOwnershipMonthlySnapshots",
                schema: "marketintelligence",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ParentCompanyId = table.Column<int>(type: "int", nullable: false),
                    HoldingAssetId = table.Column<int>(type: "int", nullable: false),
                    PeriodEndDate = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    PreviousPeriodEndDate = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    PreviousYearPeriodEndDate = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    DisclosureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousDisclosureId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreviousYearDisclosureId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CurrentQuantity = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    PreviousQuantity = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    PreviousYearQuantity = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    CurrentTotalShares = table.Column<long>(type: "bigint", nullable: true),
                    PreviousTotalShares = table.Column<long>(type: "bigint", nullable: true),
                    PreviousYearTotalShares = table.Column<long>(type: "bigint", nullable: true),
                    CurrentOwnershipPercent = table.Column<decimal>(type: "decimal(19,10)", precision: 19, scale: 10, nullable: true),
                    PreviousOwnershipPercent = table.Column<decimal>(type: "decimal(19,10)", precision: 19, scale: 10, nullable: true),
                    PreviousYearOwnershipPercent = table.Column<decimal>(type: "decimal(19,10)", precision: 19, scale: 10, nullable: true),
                    CurrentPrice = table.Column<long>(type: "bigint", nullable: true),
                    PreviousPrice = table.Column<long>(type: "bigint", nullable: true),
                    PreviousYearPrice = table.Column<long>(type: "bigint", nullable: true),
                    CurrentPriceTradeDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PreviousPriceTradeDate = table.Column<DateOnly>(type: "date", nullable: true),
                    PreviousYearPriceTradeDate = table.Column<DateOnly>(type: "date", nullable: true),
                    CurrentMarketValue = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    PreviousMarketValue = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    PreviousYearMarketValue = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    MonthlyRawQuantityChange = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    AnnualRawQuantityChange = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    MonthlyRawChangePercent = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: true),
                    AnnualRawChangePercent = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: true),
                    HasMonthlyCapitalChange = table.Column<bool>(type: "bit", nullable: true),
                    HasAnnualCapitalChange = table.Column<bool>(type: "bit", nullable: true),
                    MonthlyAdjustmentFactor = table.Column<decimal>(type: "decimal(28,12)", precision: 28, scale: 12, nullable: true),
                    AnnualAdjustmentFactor = table.Column<decimal>(type: "decimal(28,12)", precision: 28, scale: 12, nullable: true),
                    MonthlyAdjustmentStatus = table.Column<int>(type: "int", nullable: false),
                    AnnualAdjustmentStatus = table.Column<int>(type: "int", nullable: false),
                    PreviousAdjustedQuantity = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    PreviousYearAdjustedQuantity = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    PreviousAdjustedPrice = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    PreviousYearAdjustedPrice = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    MonthlyAdjustedQuantityChange = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    AnnualAdjustedQuantityChange = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    MonthlyAdjustedChangePercent = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: true),
                    AnnualAdjustedChangePercent = table.Column<decimal>(type: "decimal(28,8)", precision: 28, scale: 8, nullable: true),
                    MonthlyOwnershipPercentChange = table.Column<decimal>(type: "decimal(19,10)", precision: 19, scale: 10, nullable: true),
                    AnnualOwnershipPercentChange = table.Column<decimal>(type: "decimal(19,10)", precision: 19, scale: 10, nullable: true),
                    MovementType = table.Column<int>(type: "int", nullable: false),
                    Continuity = table.Column<int>(type: "int", nullable: false),
                    IsMinorChange = table.Column<bool>(type: "bit", nullable: false),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PortfolioOwnershipMonthlySnapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PortfolioOwnershipMonthlySnapshots_PortfolioHoldingAssets_HoldingAssetId",
                        column: x => x.HoldingAssetId,
                        principalSchema: "marketintelligence",
                        principalTable: "PortfolioHoldingAssets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioOwnershipMonthlySnapshots_HoldingAssetId_PeriodEndDate_ParentCompanyId",
                schema: "marketintelligence",
                table: "PortfolioOwnershipMonthlySnapshots",
                columns: new[] { "HoldingAssetId", "PeriodEndDate", "ParentCompanyId" });

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioOwnershipMonthlySnapshots_ParentCompanyId_PeriodEndDate_HoldingAssetId",
                schema: "marketintelligence",
                table: "PortfolioOwnershipMonthlySnapshots",
                columns: new[] { "ParentCompanyId", "PeriodEndDate", "HoldingAssetId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioOwnershipMonthlySnapshots_PeriodEndDate_HoldingAssetId_ParentCompanyId",
                schema: "marketintelligence",
                table: "PortfolioOwnershipMonthlySnapshots",
                columns: new[] { "PeriodEndDate", "HoldingAssetId", "ParentCompanyId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PortfolioOwnershipMonthlySnapshots",
                schema: "marketintelligence");

            migrationBuilder.DropColumn(
                name: "RegisteredCapitalMillionRial",
                schema: "marketintelligence",
                table: "MonthlyActivitySummaries");

            migrationBuilder.DropColumn(
                name: "UnregisteredCapitalMillionRial",
                schema: "marketintelligence",
                table: "MonthlyActivitySummaries");
        }
    }
}
