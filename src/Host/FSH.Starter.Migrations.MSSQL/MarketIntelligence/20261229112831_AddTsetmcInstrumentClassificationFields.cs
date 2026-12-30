using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FSH.Starter.Migrations.MSSQL.MarketIntelligence
{
    /// <inheritdoc />
    public partial class AddTsetmcInstrumentClassificationFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Flow",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FlowTitle",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "InstrumentDescription",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MarketGroupCode",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MarketGroupTitle",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SectorCode",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SectorName",
                schema: "dbo",
                table: "TsetmcInstruments",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Flow",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "FlowTitle",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "InstrumentDescription",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "MarketGroupCode",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "MarketGroupTitle",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "SectorCode",
                schema: "dbo",
                table: "TsetmcInstruments");

            migrationBuilder.DropColumn(
                name: "SectorName",
                schema: "dbo",
                table: "TsetmcInstruments");
        }
    }
}
