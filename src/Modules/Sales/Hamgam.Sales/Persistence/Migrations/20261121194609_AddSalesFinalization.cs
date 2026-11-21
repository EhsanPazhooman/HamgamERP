using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesFinalization : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FinalizationFacts",
                schema: "sales",
                columns: table => new
                {
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    PreviousVersion = table.Column<byte[]>(type: "binary(8)", nullable: false),
                    ResultVersion = table.Column<byte[]>(type: "binary(8)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FinalizationFacts", x => x.OrderId);
                    table.CheckConstraint("CK_FinalizationFacts_State", "[State] IN (2,3)");
                    table.ForeignKey(
                        name: "FK_FinalizationFacts_SalesOrderCommitments_OrderId",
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
                name: "FinalizationFacts",
                schema: "sales");
        }
    }
}
