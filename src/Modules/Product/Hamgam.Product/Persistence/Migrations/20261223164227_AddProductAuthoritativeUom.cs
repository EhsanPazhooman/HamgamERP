using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Product.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductAuthoritativeUom : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Uom",
                schema: "product",
                table: "Products",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Uom",
                schema: "product",
                table: "Products");
        }
    }
}
