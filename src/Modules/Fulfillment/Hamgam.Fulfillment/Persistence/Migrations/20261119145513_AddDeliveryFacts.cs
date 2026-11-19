using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Fulfillment.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDeliveryFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DeliveryFacts",
                schema: "fulfillment",
                columns: table => new
                {
                    Id = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    FulfillmentId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    DocumentId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    DocumentNumber = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DocumentNumberKeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    Receiver = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Destination = table.Column<byte[]>(type: "varbinary(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryFacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DeliveryFacts_Fulfillments_FulfillmentId",
                        column: x => x.FulfillmentId,
                        principalSchema: "fulfillment",
                        principalTable: "Fulfillments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryLineFacts",
                schema: "fulfillment",
                columns: table => new
                {
                    DeliveryId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    LineId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Position = table.Column<int>(type: "int", nullable: false),
                    SalesLineId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    QuantityBits = table.Column<byte[]>(type: "binary(16)", nullable: false),
                    Uom = table.Column<byte[]>(type: "varbinary(258)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryLineFacts", x => new { x.DeliveryId, x.LineId });
                    table.ForeignKey(
                        name: "FK_DeliveryLineFacts_DeliveryFacts_DeliveryId",
                        column: x => x.DeliveryId,
                        principalSchema: "fulfillment",
                        principalTable: "DeliveryFacts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryFacts_Company_DocumentNumberKeyHash",
                schema: "fulfillment",
                table: "DeliveryFacts",
                columns: new[] { "Company", "DocumentNumberKeyHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryFacts_DocumentId",
                schema: "fulfillment",
                table: "DeliveryFacts",
                column: "DocumentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryFacts_FulfillmentId",
                schema: "fulfillment",
                table: "DeliveryFacts",
                column: "FulfillmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryLineFacts_DeliveryId_Position",
                schema: "fulfillment",
                table: "DeliveryLineFacts",
                columns: new[] { "DeliveryId", "Position" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeliveryLineFacts",
                schema: "fulfillment");

            migrationBuilder.DropTable(
                name: "DeliveryFacts",
                schema: "fulfillment");
        }
    }
}
