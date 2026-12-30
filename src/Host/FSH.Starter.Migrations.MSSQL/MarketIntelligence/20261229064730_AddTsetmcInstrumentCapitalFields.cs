using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class AddTsetmcInstrumentCapitalFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "EtfIssuedUnits",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "EtfUnitDate",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "TotalShares",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "bigint",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EtfIssuedUnits",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "EtfUnitDate",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "TotalShares",
                schema: "dbo",
                table: "TsetmcInstruments");
        }
    }
}
