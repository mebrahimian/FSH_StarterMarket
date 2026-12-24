using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class AddFundIncomeBasis : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FundMonthlyIncomes_CompanyId_PeriodEndDate_RowSequence",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes");

            migrationBuilder.AddColumn<int>(
                name: "IncomeBasis",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_FundMonthlyIncomes_CompanyId_PeriodEndDate_IncomeBasis_RowSequence",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes",
                columns: new[] { "CompanyId", "PeriodEndDate", "IncomeBasis", "RowSequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FundMonthlyIncomes_CompanyId_PeriodEndDate_IncomeBasis_RowSequence",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes");

            migrationBuilder.DropColumn(
                name: "IncomeBasis",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes");

            migrationBuilder.CreateIndex(
                name: "IX_FundMonthlyIncomes_CompanyId_PeriodEndDate_RowSequence",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes",
                columns: new[] { "CompanyId", "PeriodEndDate", "RowSequence" },
                unique: true);
        }
    }
}
