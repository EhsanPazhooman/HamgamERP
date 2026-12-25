using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Product.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductSalesUnitPrice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "SalesUnitPriceBits",
                schema: "product",
                table: "Products",
                type: "binary(16)",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "Version",
                schema: "product",
                table: "Products",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SalesUnitPriceBits",
                schema: "product",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Version",
                schema: "product",
                table: "Products");
        }
    }
}
