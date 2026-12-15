using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerCreateIntentModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomerCreateIntents",
                schema: "sales",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    KeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    KeyBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    RequestBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    BindingVersion = table.Column<int>(type: "int", nullable: true),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Generation = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    ReconciledAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    ReconciledBy = table.Column<byte[]>(type: "varbinary(258)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerCreateIntents", x => new { x.Company, x.KeyHash });
                    table.CheckConstraint("CK_CustomerCreateIntents_Evidence", "([State] IN (0,1) AND [RequestBytes] IS NOT NULL AND [BindingVersion] IS NOT NULL) OR [State] = 2");
                    table.CheckConstraint("CK_CustomerCreateIntents_Generation", "[Generation] >= 0");
                    table.CheckConstraint("CK_CustomerCreateIntents_State", "[State] IN (0,1,2)");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            throw new NotSupportedException("Command identity evidence cannot be silently dropped.");
        }
    }
}
