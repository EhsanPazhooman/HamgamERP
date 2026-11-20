using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Fulfillment.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFulfillmentCreateRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FulfillmentCreateRequests",
                schema: "fulfillment",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    KeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    KeyBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    RequestBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    FulfillmentId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Outcome = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    ResultVersion = table.Column<byte[]>(type: "binary(8)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FulfillmentCreateRequests", x => new { x.Company, x.KeyHash });
                    table.ForeignKey(
                        name: "FK_FulfillmentCreateRequests_Fulfillments_FulfillmentId",
                        column: x => x.FulfillmentId,
                        principalSchema: "fulfillment",
                        principalTable: "Fulfillments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_FulfillmentCreateRequests_FulfillmentId",
                schema: "fulfillment",
                table: "FulfillmentCreateRequests",
                column: "FulfillmentId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FulfillmentCreateRequests",
                schema: "fulfillment");
        }
    }
}
