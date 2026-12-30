using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class AddEtfNavAndUnitHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "NavDate",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "NavRedemption",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "decimal(20,6)",
                precision: 20,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "NavSubscription",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "decimal(20,6)",
                precision: 20,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "NavTime",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "time(0)",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "EtfIssuedUnits",
                schema: "marketintelligence",
                table: "InstrumentValuationHistory",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "NavRedemption",
                schema: "marketintelligence",
                table: "InstrumentValuationHistory",
                type: "decimal(20,6)",
                precision: 20,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "NavSubscription",
                schema: "marketintelligence",
                table: "InstrumentValuationHistory",
                type: "decimal(20,6)",
                precision: 20,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<TimeOnly>(
                name: "NavTime",
                schema: "marketintelligence",
                table: "InstrumentValuationHistory",
                type: "time(0)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NavDate",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "NavRedemption",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "NavSubscription",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "NavTime",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "EtfIssuedUnits",
                schema: "marketintelligence",
                table: "InstrumentValuationHistory");

            migrationBuilder.DropColumn(
                name: "NavRedemption",
                schema: "marketintelligence",
                table: "InstrumentValuationHistory");

            migrationBuilder.DropColumn(
                name: "NavSubscription",
                schema: "marketintelligence",
                table: "InstrumentValuationHistory");

            migrationBuilder.DropColumn(
                name: "NavTime",
                schema: "marketintelligence",
                table: "InstrumentValuationHistory");
        }
    }
}
