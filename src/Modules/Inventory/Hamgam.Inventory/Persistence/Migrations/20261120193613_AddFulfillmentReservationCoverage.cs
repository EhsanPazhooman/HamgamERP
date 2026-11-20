using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Inventory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddFulfillmentReservationCoverage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "FulfillmentReservationCoverage",
                schema: "inventory",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Fulfillment = table.Column<byte[]>(type: "varbinary(258)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FulfillmentReservationCoverage", x => new { x.Company, x.Fulfillment });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "FulfillmentReservationCoverage",
                schema: "inventory");
        }
    }
}
