using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerCreateActorEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "Actor",
                schema: "sales",
                table: "CustomerOrderCreateRequests",
                type: "varbinary(258)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Actor",
                schema: "sales",
                table: "CustomerOrderCreateRequests");
        }
    }
}
