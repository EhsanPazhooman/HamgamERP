using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Inventory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStockDepartureStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OnHand",
                schema: "inventory",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Warehouse = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Good = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Uom = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    AmountBits = table.Column<byte[]>(type: "binary(16)", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OnHand", x => new { x.Company, x.Warehouse, x.Good });
                });

            migrationBuilder.CreateTable(
                name: "StockDepartures",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Fulfillment = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Line = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Good = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Warehouse = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    AmountBits = table.Column<byte[]>(type: "binary(16)", nullable: false),
                    Uom = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockDepartures", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DepartureConsumptions",
                schema: "inventory",
                columns: table => new
                {
                    DepartureId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    Reservation = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    AmountBits = table.Column<byte[]>(type: "binary(16)", nullable: false),
                    Uom = table.Column<byte[]>(type: "varbinary(258)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DepartureConsumptions", x => new { x.DepartureId, x.Position });
                    table.ForeignKey(
                        name: "FK_DepartureConsumptions_StockDepartures_DepartureId",
                        column: x => x.DepartureId,
                        principalSchema: "inventory",
                        principalTable: "StockDepartures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DepartureConsumptions_DepartureId_Reservation",
                schema: "inventory",
                table: "DepartureConsumptions",
                columns: new[] { "DepartureId", "Reservation" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_StockDepartures_Company_Fulfillment_Line",
                schema: "inventory",
                table: "StockDepartures",
                columns: new[] { "Company", "Fulfillment", "Line" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DepartureConsumptions",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "OnHand",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "StockDepartures",
                schema: "inventory");
        }
    }
}
