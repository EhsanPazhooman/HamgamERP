using System.Data.Common;
using Hamgam.Inventory.Persistence;
using Hamgam.Party.Persistence;
using Hamgam.Product.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Hamgam.G09Foundation.Tests.MigrationFixture;

// Preparation only: no connection, migration execution, database creation or cleanup.
internal sealed class OfflineMigrationFixture
{
    private readonly string connectionString;

    private OfflineMigrationFixture(string connectionString) => this.connectionString = connectionString;

    public static OfflineMigrationFixture Create(string? server, string? database, string? applicationDatabase,
        string? allowedServer, string? allowedDatabase)
    {
        if (!IsSimpleServer(server) || !IsSimpleServer(allowedServer) ||
            !IsIdentifier(database) || !IsIdentifier(applicationDatabase) || !IsIdentifier(allowedDatabase))
            throw new ArgumentException("Explicit unambiguous fixture target, application database and allowlist are required.");

        if (!string.Equals(server, allowedServer, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(database, allowedDatabase, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Fixture target does not match its allowlist.");

        if (string.Equals(database, applicationDatabase, StringComparison.OrdinalIgnoreCase) ||
            new[] { "master", "model", "msdb", "tempdb" }.Contains(database, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException("Fixture target is a protected database.");

        // Structured inputs prevent connection-string aliases, duplicate keys, failover and attach options.
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = server,
            InitialCatalog = database,
            IntegratedSecurity = true,
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = false
        };
        return new OfflineMigrationFixture(builder.ConnectionString);
    }

    // Restrict names to ASCII to reject whitespace, punctuation, Unicode and collation ambiguities.
    private static bool IsIdentifier(string? value) => value is { Length: > 0 and <= 128 } &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    // A single explicit DNS/host name or named instance; no protocol, port, aliases in a list or whitespace.
    private static bool IsSimpleServer(string? value) => value is { Length: > 0 and <= 128 } &&
        value.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or '\\') &&
        value.Count(c => c == '\\') <= 1 && !value.StartsWith('.') && !value.EndsWith('.') &&
        !value.StartsWith('\\') && !value.EndsWith('\\');

    public string GenerateScript(MigrationModule module)
    {
        using var context = CreateContext(module);
        return context.GetService<IMigrator>().GenerateScript();
    }

    private DbContext CreateContext(MigrationModule module) => module switch
    {
        MigrationModule.Party => new PartyDbContext(Options<PartyDbContext>("party")),
        MigrationModule.Product => new ProductDbContext(Options<ProductDbContext>("product")),
        MigrationModule.Inventory => new InventoryDbContext(Options<InventoryDbContext>("inventory")),
        _ => throw new ArgumentOutOfRangeException(nameof(module))
    };

    private DbContextOptions<T> Options<T>(string schema) where T : DbContext => new DbContextOptionsBuilder<T>()
        .UseSqlServer(connectionString, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", schema))
        .AddInterceptors(NoSqlConnections.Instance).Options;

    private sealed class NoSqlConnections : DbConnectionInterceptor
    {
        public static readonly NoSqlConnections Instance = new();
        public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result) => throw new InvalidOperationException("SQL connections are disabled in the offline fixture.");
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
            InterceptionResult result, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("SQL connections are disabled in the offline fixture.");
    }
}

internal enum MigrationModule { Party, Product, Inventory }
