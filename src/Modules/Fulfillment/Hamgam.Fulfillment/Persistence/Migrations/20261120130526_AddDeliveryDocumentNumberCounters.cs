using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Fulfillment.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDeliveryDocumentNumberCounters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [fulfillment].[DeliveryFacts]) THROW 51000, 'Existing Delivery Document numbers require reconciliation before counter initialization.', 1;");
            migrationBuilder.CreateTable(
                name: "DeliveryDocumentNumberCounters",
                schema: "fulfillment",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    LastNumber = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryDocumentNumberCounters", x => x.Company);
                    table.CheckConstraint("CK_DeliveryDocumentNumberCounters_Last", "[LastNumber] > 0");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeliveryDocumentNumberCounters",
                schema: "fulfillment");
        }
    }
}
