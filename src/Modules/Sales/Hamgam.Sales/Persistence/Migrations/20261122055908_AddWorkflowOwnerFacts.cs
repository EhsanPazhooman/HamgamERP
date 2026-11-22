using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkflowOwnerFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "workflow");

            migrationBuilder.CreateTable(
                name: "Decisions",
                schema: "workflow",
                columns: table => new
                {
                    Id = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Action = table.Column<string>(type: "varchar(32)", nullable: false),
                    Target = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    Context = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Decision = table.Column<int>(type: "int", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Decisions", x => x.Id);
                    table.CheckConstraint("CK_WorkflowDecisions_Value", "[Decision] IN (0,1)");
                });

            migrationBuilder.CreateTable(
                name: "MaterialRequests",
                schema: "workflow",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Operation = table.Column<string>(type: "varchar(32)", nullable: false),
                    KeyHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    KeyBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    RequestBytes = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    Outcome = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaterialRequests", x => new { x.Company, x.Operation, x.KeyHash });
                });

            migrationBuilder.CreateTable(
                name: "Revocations",
                schema: "workflow",
                columns: table => new
                {
                    DecisionId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Revocations", x => x.DecisionId);
                    table.ForeignKey(
                        name: "FK_Revocations_Decisions_DecisionId",
                        column: x => x.DecisionId,
                        principalSchema: "workflow",
                        principalTable: "Decisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Decisions_Company_Action_Target_Sequence",
                schema: "workflow",
                table: "Decisions",
                columns: new[] { "Company", "Action", "Target", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Revocations_Company_DecisionId",
                schema: "workflow",
                table: "Revocations",
                columns: new[] { "Company", "DecisionId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MaterialRequests",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "Revocations",
                schema: "workflow");

            migrationBuilder.DropTable(
                name: "Decisions",
                schema: "workflow");
        }
    }
}
