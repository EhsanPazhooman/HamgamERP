using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Fulfillment.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDestinationRequestEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DestinationRequests",
                schema: "fulfillment",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    KeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    KeyBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    FulfillmentId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    RequestBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    ResultVersion = table.Column<byte[]>(type: "binary(8)", nullable: false),
                    PreviousContext = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    PreviousAddress = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    CurrentContext = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    CurrentAddress = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    HistoryPosition = table.Column<int>(type: "int", nullable: true),
                    RecordedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DestinationRequests", x => new { x.Company, x.KeyHash });
                    table.ForeignKey(
                        name: "FK_DestinationRequests_Fulfillments_FulfillmentId",
                        column: x => x.FulfillmentId,
                        principalSchema: "fulfillment",
                        principalTable: "Fulfillments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DestinationRequests_FulfillmentId",
                schema: "fulfillment",
                table: "DestinationRequests",
                column: "FulfillmentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Destination replay evidence must not be discarded.");
        }
    }
}
