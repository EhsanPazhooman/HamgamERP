using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerOrderAcceptanceReplay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomerOrderAcceptanceRequests",
                schema: "sales",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    KeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    KeyBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    RequestBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    ResultVersion = table.Column<byte[]>(type: "binary(8)", nullable: false),
                    CommittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerOrderAcceptanceRequests", x => new { x.Company, x.KeyHash });
                    table.ForeignKey(
                        name: "FK_CustomerOrderAcceptanceRequests_CustomerOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "CustomerOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrderAcceptanceRequests_OrderId",
                schema: "sales",
                table: "CustomerOrderAcceptanceRequests",
                column: "OrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerOrderAcceptanceRequests",
                schema: "sales");
        }
    }
}
