using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Inventory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStockDepartureReplay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "StockDepartureRequests",
                schema: "inventory",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    KeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    KeyBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    RequestBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    DepartureId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    ResultVersion = table.Column<byte[]>(type: "binary(8)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StockDepartureRequests", x => new { x.Company, x.KeyHash });
                    table.ForeignKey(
                        name: "FK_StockDepartureRequests_StockDepartures_DepartureId",
                        column: x => x.DepartureId,
                        principalSchema: "inventory",
                        principalTable: "StockDepartures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_StockDepartureRequests_DepartureId",
                schema: "inventory",
                table: "StockDepartureRequests",
                column: "DepartureId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "StockDepartureRequests",
                schema: "inventory");
        }
    }
}
