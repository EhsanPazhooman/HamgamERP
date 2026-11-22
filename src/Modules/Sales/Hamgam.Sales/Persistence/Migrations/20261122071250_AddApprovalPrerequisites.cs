using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddApprovalPrerequisites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Prerequisite",
                schema: "workflow",
                table: "Decisions",
                type: "varchar(64)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "CheckpointApprovalPolicyManifests",
                schema: "configuration",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Action = table.Column<string>(type: "varchar(32)", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    ItemCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckpointApprovalPolicyManifests", x => new { x.Company, x.Action, x.Revision });
                    table.CheckConstraint("CK_ApprovalPolicyManifest_Count", "[ItemCount] >= 0");
                    table.ForeignKey(
                        name: "FK_CheckpointApprovalPolicyManifests_CheckpointApprovalPolicyHistory_Company_Action_Revision",
                        columns: x => new { x.Company, x.Action, x.Revision },
                        principalSchema: "configuration",
                        principalTable: "CheckpointApprovalPolicyHistory",
                        principalColumns: new[] { "Company", "Action", "Revision" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CheckpointApprovalPolicyItems",
                schema: "configuration",
                columns: table => new
                {
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Action = table.Column<string>(type: "varchar(32)", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Prerequisite = table.Column<string>(type: "varchar(64)", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckpointApprovalPolicyItems", x => new { x.Company, x.Action, x.Revision, x.Prerequisite });
                    table.CheckConstraint("CK_ApprovalPolicyItem_Type", "[Kind] = 1");
                    table.ForeignKey(
                        name: "FK_CheckpointApprovalPolicyItems_CheckpointApprovalPolicyManifests_Company_Action_Revision",
                        columns: x => new { x.Company, x.Action, x.Revision },
                        principalSchema: "configuration",
                        principalTable: "CheckpointApprovalPolicyManifests",
                        principalColumns: new[] { "Company", "Action", "Revision" },
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CheckpointApprovalPolicyItems",
                schema: "configuration");

            migrationBuilder.DropTable(
                name: "CheckpointApprovalPolicyManifests",
                schema: "configuration");

            migrationBuilder.DropColumn(
                name: "Prerequisite",
                schema: "workflow",
                table: "Decisions");
        }
    }
}
