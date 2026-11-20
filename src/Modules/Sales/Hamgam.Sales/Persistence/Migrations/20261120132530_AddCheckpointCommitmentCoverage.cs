using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Sales.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCheckpointCommitmentCoverage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CheckpointCommitmentCoverage",
                schema: "sales",
                columns: table => new
                {
                    OrderId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Version = table.Column<byte[]>(type: "binary(8)", nullable: false),
                    SnapshotHash = table.Column<byte[]>(type: "binary(32)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CheckpointCommitmentCoverage", x => x.OrderId);
                    table.ForeignKey(
                        name: "FK_CheckpointCommitmentCoverage_SalesOrderCommitments_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "SalesOrderCommitments",
                        principalColumn: "OrderId",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CheckpointCommitmentCoverage",
                schema: "sales");
        }
    }
}
