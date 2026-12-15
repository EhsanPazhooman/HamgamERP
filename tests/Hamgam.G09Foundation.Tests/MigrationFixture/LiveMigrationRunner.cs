using Hamgam.Inventory.Persistence;
using Hamgam.Party.Persistence;
using Hamgam.Product.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.G09Foundation.Tests.MigrationFixture;

// Explicitly invoked test infrastructure only. Never invoked by normal test discovery.
internal static class LiveMigrationRunner
{
    internal sealed record Request(string Server, string Database, string ApplicationDatabase,
        string ExpectedServerIdentity, string ExpectedLogin, bool ReadAuthorized, bool MigrateAuthorized);
    internal sealed record Observed(string Server, string Database, int DatabaseId, string Login, bool ViewDefinition, bool Elevated);

    internal static void ValidateRequest(Request request, bool mutation)
    {
        ArgumentNullException.ThrowIfNull(request);
        static bool Identifier(string? s) => s is { Length: > 0 and <= 128 } && s.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');
        if (!Identifier(request.Database) || !Identifier(request.ApplicationDatabase) ||
            string.IsNullOrWhiteSpace(request.Server) || string.IsNullOrWhiteSpace(request.ExpectedServerIdentity) ||
            string.IsNullOrWhiteSpace(request.ExpectedLogin) || !request.ReadAuthorized || (mutation && !request.MigrateAuthorized))
            throw new InvalidOperationException("Explicit target, identities and separate operation authorization are required.");
        if (new[] { "master", "model", "msdb", "tempdb", "HamgamERP", request.ApplicationDatabase }
            .Contains(request.Database, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Protected database target rejected.");
        // Reuse the existing offline fixture's stricter target parsing and allowlist checks.
        _ = OfflineMigrationFixture.Create(request.Server, request.Database, request.ApplicationDatabase, request.Server, request.Database);
    }

    internal static void ValidateObserved(Request request, Observed observed)
    {
        if (!string.Equals(request.ExpectedServerIdentity, observed.Server, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(request.Database, observed.Database, StringComparison.Ordinal) || observed.DatabaseId <= 4 ||
            !string.Equals(request.ExpectedLogin, observed.Login, StringComparison.OrdinalIgnoreCase) || !observed.ViewDefinition || observed.Elevated ||
            new[] { "master", "model", "msdb", "tempdb", "HamgamERP", request.ApplicationDatabase }
                .Contains(observed.Database, StringComparer.OrdinalIgnoreCase))
            throw new InvalidOperationException("Observed SQL identity does not match the approved disposable target.");
    }

    // Read-only mode does not authorize migration; the caller must separately authorize mutation.
    internal static async Task RunAsync(Request request, bool migrate, CancellationToken cancellationToken = default)
    {
        ValidateRequest(request, migrate);
        var settings = new SqlConnectionStringBuilder
        {
            DataSource = request.Server, InitialCatalog = request.Database, IntegratedSecurity = true,
            Encrypt = SqlConnectionEncryptOption.Mandatory, TrustServerCertificate = false, Pooling = false
        };
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT CAST(SERVERPROPERTY('ServerName') AS nvarchar(128)), DB_NAME(), DB_ID(), ORIGINAL_LOGIN(), HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), IS_SRVROLEMEMBER('sysadmin'), IS_MEMBER('db_owner')";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken) || Enumerable.Range(0, 7).Any(reader.IsDBNull))
                throw new InvalidOperationException("SQL target identity unavailable.");
            ValidateObserved(request, new(reader.GetString(0), reader.GetString(1), reader.GetInt32(2), reader.GetString(3),
                reader.GetInt32(4) == 1, reader.GetInt32(5) != 0 || reader.GetInt32(6) != 0));
        }
        if (!migrate) return;

        // A fresh disposable database is mandatory; never reconcile or reset an existing database here.
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT COUNT(*) FROM sys.objects WHERE is_ms_shipped = 0";
            if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) != 0)
                throw new InvalidOperationException("Disposable database is not empty; migration stopped.");
        }
        await using var party = new PartyDbContext(new DbContextOptionsBuilder<PartyDbContext>()
            .UseSqlServer(connection, s => s.MigrationsHistoryTable("__EFMigrationsHistory", "party")).Options);
        await using var product = new ProductDbContext(new DbContextOptionsBuilder<ProductDbContext>()
            .UseSqlServer(connection, s => s.MigrationsHistoryTable("__EFMigrationsHistory", "product")).Options);
        await using var inventory = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>()
            .UseSqlServer(connection, s => s.MigrationsHistoryTable("__EFMigrationsHistory", "inventory")).Options);
        foreach (var context in new DbContext[] { party, product, inventory })
        {
            await context.Database.MigrateAsync(cancellationToken);
            if ((await context.Database.GetPendingMigrationsAsync(cancellationToken)).Any())
                throw new InvalidOperationException("Migration history is incomplete.");
        }
        await VerifySchemaAsync(connection, cancellationToken);
    }

    private static async Task VerifySchemaAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        // Names are fixed to the reviewed migrations, never user-supplied SQL.
        const string sql = """
            SELECT CASE WHEN
              OBJECT_ID(N'party.CustomerRelationships', N'U') IS NOT NULL AND
              OBJECT_ID(N'party.CustomerRelationshipHistory', N'U') IS NOT NULL AND
              OBJECT_ID(N'party.LifecycleCommandOutcomes', N'U') IS NOT NULL AND
              OBJECT_ID(N'product.Products', N'U') IS NOT NULL AND OBJECT_ID(N'inventory.Warehouses', N'U') IS NOT NULL AND
              OBJECT_ID(N'party.__EFMigrationsHistory', N'U') IS NOT NULL AND
              OBJECT_ID(N'product.__EFMigrationsHistory', N'U') IS NOT NULL AND OBJECT_ID(N'inventory.__EFMigrationsHistory', N'U') IS NOT NULL AND
              (SELECT COUNT(*) FROM sys.key_constraints WHERE type = 'PK' AND parent_object_id IN
                (OBJECT_ID(N'party.CustomerRelationships'), OBJECT_ID(N'party.CustomerRelationshipHistory'), OBJECT_ID(N'party.LifecycleCommandOutcomes'),
                 OBJECT_ID(N'product.Products'), OBJECT_ID(N'inventory.Warehouses'), OBJECT_ID(N'party.__EFMigrationsHistory'),
                 OBJECT_ID(N'product.__EFMigrationsHistory'), OBJECT_ID(N'inventory.__EFMigrationsHistory'))) = 8 AND
              EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_CustomerRelationshipHistory_CustomerRelationships_RelationshipId' AND parent_object_id = OBJECT_ID(N'party.CustomerRelationshipHistory')) AND
              EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Relationship_Kind' AND parent_object_id = OBJECT_ID(N'party.CustomerRelationships')) AND
              EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Relationship_State' AND parent_object_id = OBJECT_ID(N'party.CustomerRelationships')) AND
              EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_Products_Kind' AND parent_object_id = OBJECT_ID(N'product.Products')) AND
              EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerRelationships_CompanyKey_PartyKind_PartyKey' AND object_id = OBJECT_ID(N'party.CustomerRelationships') AND is_unique = 1) AND
              EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_CustomerRelationshipHistory_RelationshipId' AND object_id = OBJECT_ID(N'party.CustomerRelationshipHistory')) AND
              (SELECT COUNT(*) FROM party.__EFMigrationsHistory WHERE MigrationId IN (N'20261106130955_InitialPartyRelationship', N'20261107090457_LifecycleOutcomeCandidate')) = 2 AND
              EXISTS (SELECT 1 FROM product.__EFMigrationsHistory WHERE MigrationId = N'20261107201031_InitialProductCandidate') AND
              EXISTS (SELECT 1 FROM inventory.__EFMigrationsHistory WHERE MigrationId = N'20261107201031_InitialWarehouseCandidate')
              THEN 1 ELSE 0 END
            """;
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) != 1)
            throw new InvalidOperationException("Migration schema assertions failed.");
    }
}
