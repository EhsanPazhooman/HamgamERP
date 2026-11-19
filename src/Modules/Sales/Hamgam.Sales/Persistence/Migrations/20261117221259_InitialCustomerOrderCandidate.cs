using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCustomerOrderCandidate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "sales");

            migrationBuilder.CreateTable(
                name: "CustomerOrderNumberCounters",
                schema: "sales",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    LastNumber = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerOrderNumberCounters", x => x.Company);
                    table.CheckConstraint("CK_CustomerOrderNumberCounters_Last", "[LastNumber] > 0");
                });

            migrationBuilder.CreateTable(
                name: "CustomerOrders",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Relationship = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    NumberSequence = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerOrders", x => x.Id);
                    table.CheckConstraint("CK_CustomerOrders_Sequence", "[NumberSequence] > 0");
                    table.CheckConstraint("CK_CustomerOrders_State", "[State] IN (0,1,2)");
                });

            migrationBuilder.CreateTable(
                name: "CustomerOrderCreateRequests",
                schema: "sales",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    KeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    KeyBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    RequestBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    CommittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerOrderCreateRequests", x => new { x.Company, x.KeyHash });
                    table.ForeignKey(
                        name: "FK_CustomerOrderCreateRequests_CustomerOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "CustomerOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerOrderHistory",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerOrderHistory", x => x.Id);
                    table.CheckConstraint("CK_CustomerOrderHistory_State", "[State] IN (1,2)");
                    table.ForeignKey(
                        name: "FK_CustomerOrderHistory_CustomerOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "CustomerOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CustomerOrderLines",
                schema: "sales",
                columns: table => new
                {
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    LineId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Product = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Uom = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    QuantityBits = table.Column<byte[]>(type: "binary(16)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerOrderLines", x => new { x.OrderId, x.Position });
                    table.ForeignKey(
                        name: "FK_CustomerOrderLines_CustomerOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "CustomerOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrderCreateRequests_OrderId",
                schema: "sales",
                table: "CustomerOrderCreateRequests",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrderHistory_OrderId",
                schema: "sales",
                table: "CustomerOrderHistory",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrderLines_OrderId_LineId",
                schema: "sales",
                table: "CustomerOrderLines",
                columns: new[] { "OrderId", "LineId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerOrders_Company_NumberSequence",
                schema: "sales",
                table: "CustomerOrders",
                columns: new[] { "Company", "NumberSequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerOrderCreateRequests",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "CustomerOrderHistory",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "CustomerOrderLines",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "CustomerOrderNumberCounters",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "CustomerOrders",
                schema: "sales");
        }
    }
}
