using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerOrderBundleSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BundleCode",
                schema: "sales",
                table: "CustomerOrderLines",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "BundleGroupId",
                schema: "sales",
                table: "CustomerOrderLines",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BundleName",
                schema: "sales",
                table: "CustomerOrderLines",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BundleCode",
                schema: "sales",
                table: "CustomerOrderLines");

            migrationBuilder.DropColumn(
                name: "BundleGroupId",
                schema: "sales",
                table: "CustomerOrderLines");

            migrationBuilder.DropColumn(
                name: "BundleName",
                schema: "sales",
                table: "CustomerOrderLines");
        }
    }
}
