using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class AddPortfolioPerformanceSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PortfolioPerformanceSnapshots",
                schema: "marketintelligence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    Symbol = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PeriodEndDate = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    CurrentPortfolioValue = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    PreviousYearPortfolioValue = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    MonthlyYoYValueGrowthPercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    RollingThreeMonthChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PreviousYearRollingThreeMonthChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    ThreeMonthYoYGrowthDifference = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    RollingSixMonthChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PreviousYearRollingSixMonthChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    SixMonthYoYGrowthDifference = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    YearToDateChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PreviousYearToDateChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    YearToDateYoYGrowthDifference = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    ThreeMonthChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    SixMonthChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    TwelveMonthChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    TwentyFourMonthChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    SixtyMonthChangePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrentVsThreeMonthAveragePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrentVsSixMonthAveragePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrentVsTwelveMonthAveragePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrentVsTwentyFourMonthAveragePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrentVsSixtyMonthAveragePercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    ThreeMonthHigh = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    ThreeMonthHighPeriod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    SixMonthHigh = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    SixMonthHighPeriod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    TwelveMonthHigh = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    TwelveMonthHighPeriod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    TwentyFourMonthHigh = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    TwentyFourMonthHighPeriod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    SixtyMonthHigh = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: true),
                    SixtyMonthHighPeriod = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    CurrentVsThreeMonthHighPercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrentVsSixMonthHighPercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrentVsTwelveMonthHighPercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrentVsTwentyFourMonthHighPercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrentVsSixtyMonthHighPercent = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    SourceValuationAsOfDate = table.Column<DateOnly>(type: "date", nullable: true),
                    SourceValuationUpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    AvailableHistoryMonths = table.Column<int>(type: "int", nullable: false),
                    CalculatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PortfolioPerformanceSnapshots", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioPerformanceSnapshots_CompanyId_PeriodEndDate",
                schema: "marketintelligence",
                table: "PortfolioPerformanceSnapshots",
                columns: new[] { "CompanyId", "PeriodEndDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PortfolioPerformanceSnapshots_PeriodEndDate",
                schema: "marketintelligence",
                table: "PortfolioPerformanceSnapshots",
                column: "PeriodEndDate");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PortfolioPerformanceSnapshots",
                schema: "marketintelligence");
        }
    }
}
