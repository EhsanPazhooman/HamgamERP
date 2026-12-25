using Xunit;

namespace Hamgam.G09Foundation.Tests.MigrationFixture;

public sealed class OfflineMigrationFixtureTests
{
    private const string Server = "DEVHOST";
    private const string TestDatabase = "Disposable_123";
    private const string ApplicationDatabase = "Application_456";

    [Theory]
    [InlineData(null, TestDatabase, ApplicationDatabase, Server, TestDatabase)]
    [InlineData(Server, null, ApplicationDatabase, Server, TestDatabase)]
    [InlineData(Server, TestDatabase, null, Server, TestDatabase)]
    [InlineData(Server, TestDatabase, ApplicationDatabase, null, TestDatabase)]
    [InlineData(Server, TestDatabase, ApplicationDatabase, Server, null)]
    [InlineData(Server, "", ApplicationDatabase, Server, TestDatabase)]
    [InlineData(Server, " Disposable_123", ApplicationDatabase, Server, " Disposable_123")]
    [InlineData(Server, "Disposable_123 ", ApplicationDatabase, Server, "Disposable_123 ")]
    [InlineData(Server, "Disposablé", ApplicationDatabase, Server, "Disposablé")]
    [InlineData(Server + ";Database=master", TestDatabase, ApplicationDatabase, Server + ";Database=master", TestDatabase)]
    [InlineData(Server, TestDatabase, ApplicationDatabase, "OTHERHOST", TestDatabase)]
    [InlineData(Server, TestDatabase, ApplicationDatabase, Server, "OtherDatabase")]
    public void Rejects_missing_ambiguous_and_non_allowlisted_targets(string? server, string? database,
        string? applicationDatabase, string? allowedServer, string? allowedDatabase) =>
        Assert.Throws<ArgumentException>(() => OfflineMigrationFixture.Create(server, database, applicationDatabase, allowedServer, allowedDatabase));

    [Theory]
    [InlineData("master")]
    [InlineData("MODEL")]
    [InlineData("MsDb")]
    [InlineData("tempdb")]
    [InlineData("application_456")]
    public void Rejects_system_and_configured_application_databases(string database) =>
        Assert.Throws<ArgumentException>(() => OfflineMigrationFixture.Create(Server, database, ApplicationDatabase, Server, database));

    [Theory]
    [InlineData(0, "[party].[__EFMigrationsHistory]", "20261107090457_LifecycleOutcomeCandidate")]
    [InlineData(1, "[product].[__EFMigrationsHistory]", "20261107201031_InitialProductCandidate")]
    [InlineData(2, "[inventory].[__EFMigrationsHistory]", "20261107201031_InitialWarehouseCandidate")]
    public void Generates_repeatable_offline_scripts_with_module_history(int moduleNumber, string history, string migration)
    {
        var fixture = OfflineMigrationFixture.Create(Server, TestDatabase, ApplicationDatabase, Server, TestDatabase);
        var module = (MigrationModule)moduleNumber;
        var first = fixture.GenerateScript(module);
        Assert.Contains(history, first);
        Assert.Contains(migration, first);
        Assert.Equal(first, fixture.GenerateScript(module));
    }

    [Fact]
    public void Product_price_upgrade_keeps_existing_products_unconfigured()
    {
        var fixture = OfflineMigrationFixture.Create(Server, TestDatabase, ApplicationDatabase, Server, TestDatabase);
        var script = fixture.GenerateScript(MigrationModule.Product);
        Assert.Contains("ALTER TABLE [product].[Products] ADD [SalesUnitPriceBits] binary(16) NULL", script);
        Assert.Contains("ALTER TABLE [product].[Products] ADD [Version] rowversion NOT NULL", script);
        Assert.DoesNotContain("UPDATE [product].[Products]", script);
        Assert.DoesNotContain("DELETE FROM [product].[Products]", script);
    }

    [Fact]
    public void Unknown_module_is_rejected()
    {
        var fixture = OfflineMigrationFixture.Create(Server, TestDatabase, ApplicationDatabase, Server, TestDatabase);
        Assert.Throws<ArgumentOutOfRangeException>(() => fixture.GenerateScript((MigrationModule)999));
    }
}
