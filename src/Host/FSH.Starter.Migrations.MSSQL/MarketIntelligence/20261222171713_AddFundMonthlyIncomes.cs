using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class AddFundMonthlyIncomes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FundMonthlyIncomes",
                schema: "marketintelligence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CompanyId = table.Column<int>(type: "int", nullable: false),
                    DisclosureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TracingNo = table.Column<long>(type: "bigint", nullable: false),
                    PeriodEndDate = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    PublishDateTime = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowSequence = table.Column<int>(type: "int", nullable: false),
                    IncomeType = table.Column<byte>(type: "tinyint", nullable: false),
                    RawDescription = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    NoteReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IncomeAmount = table.Column<decimal>(type: "decimal(28,6)", precision: 28, scale: 6, nullable: false),
                    IncomeWeightPercent = table.Column<decimal>(type: "decimal(18,10)", precision: 18, scale: 10, nullable: true),
                    TotalAssetsWeightPercent = table.Column<decimal>(type: "decimal(18,10)", precision: 18, scale: 10, nullable: true),
                    ParsedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FundMonthlyIncomes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FundMonthlyIncomes_CompanyId_PeriodEndDate_RowSequence",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes",
                columns: new[] { "CompanyId", "PeriodEndDate", "RowSequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FundMonthlyIncomes_DisclosureId",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes",
                column: "DisclosureId");

            migrationBuilder.CreateIndex(
                name: "IX_FundMonthlyIncomes_TracingNo",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes",
                column: "TracingNo");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FundMonthlyIncomes",
                schema: "marketintelligence");
        }
    }
}
