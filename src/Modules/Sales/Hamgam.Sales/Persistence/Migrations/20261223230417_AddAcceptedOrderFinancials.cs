using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAcceptedOrderFinancials : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "DiscountBits",
                schema: "sales",
                table: "SalesOrders",
                type: "varbinary(16)",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "DiscountBits",
                schema: "sales",
                table: "SalesOrderCommitments",
                type: "varbinary(16)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AcceptedPricing",
                schema: "sales",
                table: "CustomerOrders",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DiscountBits",
                schema: "sales",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "DiscountBits",
                schema: "sales",
                table: "SalesOrderCommitments");

            migrationBuilder.DropColumn(
                name: "AcceptedPricing",
                schema: "sales",
                table: "CustomerOrders");
        }
    }
}
