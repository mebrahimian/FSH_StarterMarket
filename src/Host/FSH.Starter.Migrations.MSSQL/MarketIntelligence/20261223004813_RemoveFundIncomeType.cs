using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class RemoveFundIncomeType : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IncomeType",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "IncomeType",
                schema: "marketintelligence",
                table: "FundMonthlyIncomes",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0);
        }
    }
}
