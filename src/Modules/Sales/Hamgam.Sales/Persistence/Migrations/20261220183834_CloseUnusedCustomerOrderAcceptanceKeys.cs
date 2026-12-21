using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CloseUnusedCustomerOrderAcceptanceKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClosedCustomerOrderAcceptanceKeys",
                schema: "sales",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    KeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    KeyBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    RequestBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClosedCustomerOrderAcceptanceKeys", x => new { x.Company, x.KeyHash });
                    table.ForeignKey(
                        name: "FK_ClosedCustomerOrderAcceptanceKeys_CustomerOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "CustomerOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClosedCustomerOrderAcceptanceKeys_OrderId",
                schema: "sales",
                table: "ClosedCustomerOrderAcceptanceKeys",
                column: "OrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClosedCustomerOrderAcceptanceKeys",
                schema: "sales");
        }
    }
}
