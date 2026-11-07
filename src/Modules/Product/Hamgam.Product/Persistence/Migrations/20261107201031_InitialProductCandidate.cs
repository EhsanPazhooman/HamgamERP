using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Product.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialProductCandidate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "product");

            migrationBuilder.CreateTable(
                name: "Products",
                schema: "product",
                columns: table => new
                {
                    Id = table.Column<byte[]>(type: "varbinary(258)", maxLength: 258, nullable: false),
                    CompanyKey = table.Column<byte[]>(type: "varbinary(258)", maxLength: 258, nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Products", x => x.Id);
                    table.CheckConstraint("CK_Products_Kind", "[Kind] IN (1, 2)");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Products",
                schema: "product");
        }
    }
}
