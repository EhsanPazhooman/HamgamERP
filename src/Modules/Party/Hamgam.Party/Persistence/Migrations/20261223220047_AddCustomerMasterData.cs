using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Party.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCustomerMasterData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Address",
                schema: "party",
                table: "CustomerRelationships",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustomerCode",
                schema: "party",
                table: "CustomerRelationships",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true,
                collation: "Latin1_General_100_CI_AS_SC");

            migrationBuilder.AddColumn<string>(
                name: "NationalIdentifier",
                schema: "party",
                table: "CustomerRelationships",
                type: "nvarchar(11)",
                maxLength: 11,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Phone",
                schema: "party",
                table: "CustomerRelationships",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            // The displayed legacy customer code was the decoded relationship ID.
            // Refuse ambiguous case-insensitive codes before creating the unique index.
            migrationBuilder.Sql("""
                UPDATE r SET CustomerCode = referenceCode.Code
                FROM party.CustomerRelationships r
                CROSS APPLY (
                    SELECT STRING_AGG(decoded.CodeUnit, N'') WITHIN GROUP (ORDER BY decoded.Position) AS Code
                    FROM (
                        SELECT positions.n AS Position,
                            CONVERT(nvarchar(1), SUBSTRING(r.Id, 4 + 2 * positions.n, 1)
                                + SUBSTRING(r.Id, 3 + 2 * positions.n, 1)) AS CodeUnit
                        FROM (VALUES (0),(16),(32),(48),(64),(80),(96),(112)) high(n)
                        CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15)) low(n)
                        CROSS APPLY (VALUES (high.n + low.n)) positions(n)
                        WHERE positions.n < (DATALENGTH(r.Id) - 2) / 2
                    ) decoded
                ) referenceCode;
                IF EXISTS (SELECT 1 FROM party.CustomerRelationships WHERE CustomerCode IS NULL OR LTRIM(RTRIM(CustomerCode)) = N'')
                    THROW 51000, 'Existing customer reference code is invalid.', 1;
                IF EXISTS (SELECT 1 FROM party.CustomerRelationships GROUP BY CompanyKey, CustomerCode HAVING COUNT(*) > 1)
                    THROW 51000, 'Existing customer reference codes collide.', 1;
                """);
            migrationBuilder.AlterColumn<string>(
                name: "CustomerCode", schema: "party", table: "CustomerRelationships",
                type: "nvarchar(128)", maxLength: 128, nullable: false,
                collation: "Latin1_General_100_CI_AS_SC", oldClrType: typeof(string),
                oldType: "nvarchar(128)", oldMaxLength: 128, oldNullable: true,
                oldCollation: "Latin1_General_100_CI_AS_SC");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerRelationships_CompanyKey_CustomerCode",
                schema: "party",
                table: "CustomerRelationships",
                columns: new[] { "CompanyKey", "CustomerCode" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CustomerRelationships_CompanyKey_CustomerCode",
                schema: "party",
                table: "CustomerRelationships");

            migrationBuilder.DropColumn(
                name: "Address",
                schema: "party",
                table: "CustomerRelationships");

            migrationBuilder.DropColumn(
                name: "CustomerCode",
                schema: "party",
                table: "CustomerRelationships");

            migrationBuilder.DropColumn(
                name: "NationalIdentifier",
                schema: "party",
                table: "CustomerRelationships");

            migrationBuilder.DropColumn(
                name: "Phone",
                schema: "party",
                table: "CustomerRelationships");
        }
    }
}
