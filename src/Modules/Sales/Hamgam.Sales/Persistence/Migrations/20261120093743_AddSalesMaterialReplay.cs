using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesMaterialReplay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SalesMaterialRequests",
                schema: "sales",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Action = table.Column<int>(type: "int", nullable: false),
                    KeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    KeyBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    RequestBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Outcome = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    ResultVersion = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CommittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SalesMaterialRequests", x => new { x.Company, x.Action, x.KeyHash });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SalesMaterialRequests",
                schema: "sales");
        }
    }
}
