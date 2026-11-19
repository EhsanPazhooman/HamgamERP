using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesCommitmentFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SalesOrderCommitments",
                schema: "sales",
                columns: table => new
                {
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    PartyKind = table.Column<int>(type: "int", nullable: false),
                    PartyId = table.Column<byte[]>(type: "varbinary(258)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderCommitments", x => x.OrderId);
                    table.ForeignKey(
                        name: "FK_SalesOrderCommitments_SalesOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "SalesOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SalesOrderCommitmentLines",
                schema: "sales",
                columns: table => new
                {
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    LineId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    SourceLine = table.Column<byte[]>(type: "varbinary(258)", nullable: true),
                    Product = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    QuantityBits = table.Column<byte[]>(type: "binary(16)", nullable: false),
                    Uom = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    PriceBits = table.Column<byte[]>(type: "binary(16)", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ProductKind = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderCommitmentLines", x => new { x.OrderId, x.LineId });
                    table.ForeignKey(
                        name: "FK_SalesOrderCommitmentLines_SalesOrderCommitments_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "SalesOrderCommitments",
                        principalColumn: "OrderId",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SalesOrderCommitmentLines",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "SalesOrderCommitments",
                schema: "sales");
        }
    }
}
