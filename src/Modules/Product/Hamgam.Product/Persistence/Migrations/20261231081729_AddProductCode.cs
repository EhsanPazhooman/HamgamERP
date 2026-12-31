using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Product.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProductCode : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                schema: "product",
                table: "Products",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true,
                collation: "Latin1_General_100_CI_AS_SC");

            // Legacy reference codes were the V1 IDs decoded as big-endian UTF-16.
            // Refuse ambiguous or noncanonical values before enforcing uniqueness.
            const string backfill = """
                UPDATE p SET Code = legacy.Code
                FROM product.Products p
                CROSS APPLY (
                    SELECT STRING_AGG(decoded.CodeUnit, N'') WITHIN GROUP (ORDER BY decoded.Position) AS Code
                    FROM (
                        SELECT positions.n AS Position,
                            CONVERT(nvarchar(1), SUBSTRING(p.Id, 4 + 2 * positions.n, 1)
                                + SUBSTRING(p.Id, 3 + 2 * positions.n, 1)) AS CodeUnit
                        FROM (VALUES (0),(16),(32),(48),(64),(80),(96),(112)) high(n)
                        CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15)) low(n)
                        CROSS APPLY (VALUES (high.n + low.n)) positions(n)
                        WHERE positions.n < (DATALENGTH(p.Id) - 2) / 2
                    ) decoded
                ) legacy;

                DECLARE @edgeWhitespace nvarchar(25) =
                    NCHAR(9) + NCHAR(10) + NCHAR(11) + NCHAR(12) + NCHAR(13) + NCHAR(32) + NCHAR(133) + NCHAR(160)
                    + NCHAR(5760) + NCHAR(8192) + NCHAR(8193) + NCHAR(8194) + NCHAR(8195) + NCHAR(8196)
                    + NCHAR(8197) + NCHAR(8198) + NCHAR(8199) + NCHAR(8200) + NCHAR(8201) + NCHAR(8202)
                    + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288);
                IF EXISTS (SELECT 1 FROM product.Products
                    WHERE Code IS NULL OR DATALENGTH(Code) = 0
                    OR DATALENGTH(Code) <> DATALENGTH(TRIM(@edgeWhitespace COLLATE Latin1_General_100_BIN2 FROM Code)))
                    THROW 51000, 'Invalid legacy product reference code. Review before applying this migration.', 1;
                IF EXISTS (SELECT 1 FROM product.Products GROUP BY CompanyKey, Code HAVING COUNT_BIG(*) > 1)
                    THROW 51000, 'Legacy product reference codes collide within a company. Review before applying this migration.', 1;
                """;
            // Defer column binding when an idempotent script is compiled before the column exists.
            migrationBuilder.Sql("EXEC(N'" + backfill.Replace("'", "''") + "');");

            migrationBuilder.AlterColumn<string>(
                name: "Code",
                schema: "product",
                table: "Products",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: false,
                collation: "Latin1_General_100_CI_AS_SC",
                oldClrType: typeof(string),
                oldType: "nvarchar(128)",
                oldMaxLength: 128,
                oldNullable: true,
                oldCollation: "Latin1_General_100_CI_AS_SC");

            migrationBuilder.CreateIndex(
                name: "IX_Products_CompanyKey_Code",
                schema: "product",
                table: "Products",
                columns: new[] { "CompanyKey", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_CompanyKey_Code",
                schema: "product",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Code",
                schema: "product",
                table: "Products");
        }
    }
}
