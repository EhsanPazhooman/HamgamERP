using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Fulfillment.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFulfillmentNumberCounters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [fulfillment].[Fulfillments]) THROW 51000, 'Existing Fulfillment numbers require reconciliation before counter initialization.', 1;");
            migrationBuilder.CreateTable(
                name: "FulfillmentNumberCounters",
                schema: "fulfillment",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    LastNumber = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FulfillmentNumberCounters", x => x.Company);
                    table.CheckConstraint("CK_FulfillmentNumberCounters_Last", "[LastNumber] > 0");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FulfillmentNumberCounters",
                schema: "fulfillment");
        }
    }
}
