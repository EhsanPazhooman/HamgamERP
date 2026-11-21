using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesTerminationFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TerminationFacts",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    LineId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Product = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Uom = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    AmountBits = table.Column<byte[]>(type: "binary(16)", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    SourceAction = table.Column<string>(type: "varchar(32)", nullable: false),
                    PreviousVersion = table.Column<byte[]>(type: "binary(8)", nullable: false),
                    ResultVersion = table.Column<byte[]>(type: "binary(8)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TerminationFacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TerminationFacts_SalesOrderCommitments_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "SalesOrderCommitments",
                        principalColumn: "OrderId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TerminationFacts_Company_OrderId_Sequence",
                schema: "sales",
                table: "TerminationFacts",
                columns: new[] { "Company", "OrderId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TerminationFacts_OrderId",
                schema: "sales",
                table: "TerminationFacts",
                column: "OrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TerminationFacts",
                schema: "sales");
        }
    }
}
