using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCheckpointApprovalPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "configuration");

            migrationBuilder.CreateTable(
                name: "CheckpointApprovalPolicyHistory",
                schema: "configuration",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Action = table.Column<string>(type: "varchar(32)", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Requirement = table.Column<int>(type: "int", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckpointApprovalPolicyHistory", x => new { x.Company, x.Action, x.Revision });
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CheckpointApprovalPolicyHistory",
                schema: "configuration");
        }
    }
}
