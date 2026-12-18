using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Inventory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CloseUnusedStockDepartureKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClosedStockDepartureKeys",
                schema: "inventory",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    KeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    KeyBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Fulfillment = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClosedStockDepartureKeys", x => new { x.Company, x.KeyHash });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClosedStockDepartureKeys",
                schema: "inventory");
        }
    }
}
