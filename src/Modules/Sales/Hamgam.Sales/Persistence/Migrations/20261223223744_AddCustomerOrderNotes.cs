using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerOrderNotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Notes",
                schema: "sales",
                table: "CustomerOrders",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Notes",
                schema: "sales",
                table: "CustomerOrders");
        }
    }
}
