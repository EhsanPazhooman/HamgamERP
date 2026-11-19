using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesDraftNumberOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Existing numbers need an approved historical canonicalization and counter seed.
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [sales].[SalesOrders]) THROW 51000, 'Sales Order number ownership requires historical reconciliation before migration.', 1;");
            migrationBuilder.AddColumn<byte[]>(
                name: "NumberKeyHash",
                schema: "sales",
                table: "SalesOrders",
                type: "binary(32)",
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateTable(
                name: "SalesOrderNumberCounters",
                schema: "sales",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    LastNumber = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesOrderNumberCounters", x => x.Company);
                    table.CheckConstraint("CK_SalesOrderNumberCounters_Last", "[LastNumber] > 0");
                });

            migrationBuilder.CreateIndex(
                name: "IX_SalesOrders_Company_NumberKeyHash",
                schema: "sales",
                table: "SalesOrders",
                columns: new[] { "Company", "NumberKeyHash" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SalesOrderNumberCounters",
                schema: "sales");

            migrationBuilder.DropIndex(
                name: "IX_SalesOrders_Company_NumberKeyHash",
                schema: "sales",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "NumberKeyHash",
                schema: "sales",
                table: "SalesOrders");
        }
    }
}
