using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Party.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialPartyRelationship : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "party");

            migrationBuilder.CreateTable(
                name: "CustomerRelationships",
                schema: "party",
                columns: table => new
                {
                    Id = table.Column<byte[]>(type: "varbinary(258)", maxLength: 258, nullable: false),
                    CompanyKey = table.Column<byte[]>(type: "varbinary(258)", maxLength: 258, nullable: false),
                    PartyKind = table.Column<byte>(type: "tinyint", nullable: false),
                    PartyKey = table.Column<byte[]>(type: "varbinary(258)", maxLength: 258, nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerRelationships", x => x.Id);
                    table.CheckConstraint("CK_Relationship_Kind", "[PartyKind] IN (1, 2)");
                    table.CheckConstraint("CK_Relationship_State", "[State] IN (0, 1)");
                });

            migrationBuilder.CreateTable(
                name: "CustomerRelationshipHistory",
                schema: "party",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    RelationshipId = table.Column<byte[]>(type: "varbinary(258)", maxLength: 258, nullable: false),
                    State = table.Column<int>(type: "int", nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerRelationshipHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CustomerRelationshipHistory_CustomerRelationships_RelationshipId",
                        column: x => x.RelationshipId,
                        principalSchema: "party",
                        principalTable: "CustomerRelationships",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CustomerRelationshipHistory_RelationshipId",
                schema: "party",
                table: "CustomerRelationshipHistory",
                column: "RelationshipId");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerRelationships_CompanyKey_PartyKind_PartyKey",
                schema: "party",
                table: "CustomerRelationships",
                columns: new[] { "CompanyKey", "PartyKind", "PartyKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerRelationshipHistory",
                schema: "party");

            migrationBuilder.DropTable(
                name: "CustomerRelationships",
                schema: "party");
        }
    }
}
