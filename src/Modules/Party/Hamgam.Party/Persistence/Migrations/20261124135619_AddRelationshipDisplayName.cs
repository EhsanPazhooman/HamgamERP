using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Party.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddRelationshipDisplayName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DisplayName",
                schema: "party",
                table: "CustomerRelationships",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DisplayName",
                schema: "party",
                table: "CustomerRelationships");
        }
    }
}
