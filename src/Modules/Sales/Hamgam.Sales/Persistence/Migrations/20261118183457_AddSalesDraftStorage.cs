using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesDraftStorage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SalesOrders",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Number = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceKind = table.Column<int>(type: "int", nullable: false),
                    SourceOrder = table.Column<byte[]>(type: "varbinary(258)", nullable: true),
                    Relationship = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrders", x => x.Id);
                    table.CheckConstraint("CK_SalesOrders_Source", "([SourceKind] = 0 AND [SourceOrder] IS NULL) OR ([SourceKind] = 1 AND [SourceOrder] IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "SalesOrderLines",
                schema: "sales",
                columns: table => new
                {
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    LineId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    SourceLine = table.Column<byte[]>(type: "varbinary(258)", nullable: true),
                    Product = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Uom = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    QuantityBits = table.Column<byte[]>(type: "binary(16)", nullable: false),
                    PriceBits = table.Column<byte[]>(type: "binary(16)", nullable: true),
                    Currency = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderLines", x => new { x.OrderId, x.LineId });
                    table.CheckConstraint("CK_SalesOrderLines_Money", "([PriceBits] IS NULL AND [Currency] IS NULL) OR ([PriceBits] IS NOT NULL AND [Currency] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_SalesOrderLines_SalesOrders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "SalesOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_Company_SourceOrder",
                schema: "sales",
                table: "SalesOrders",
                columns: new[] { "Company", "SourceOrder" },
                unique: true,
                filter: "[SourceOrder] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SalesOrderLines",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "SalesOrders",
                schema: "sales");
        }
    }
}
