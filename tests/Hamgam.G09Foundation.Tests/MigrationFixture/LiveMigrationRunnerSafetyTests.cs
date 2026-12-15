using Xunit;

namespace Hamgam.G09Foundation.Tests.MigrationFixture;

public sealed class LiveMigrationRunnerSafetyTests
{
    private static LiveMigrationRunner.Request Valid() => new("TESTHOST", "Disposable_Test", "ApplicationDb", "TESTHOST", "TESTHOST\\tester", true, true);
    private static LiveMigrationRunner.Observed Identity() => new("TESTHOST", "Disposable_Test", 7, "TESTHOST\\tester", true, false);

    [Fact]
    public void Requires_separate_read_and_mutation_authorization()
    {
        Assert.Throws<InvalidOperationException>(() => LiveMigrationRunner.ValidateRequest(Valid() with { ReadAuthorized = false }, false));
        Assert.Throws<InvalidOperationException>(() => LiveMigrationRunner.ValidateRequest(Valid() with { MigrateAuthorized = false }, true));
        LiveMigrationRunner.ValidateRequest(Valid() with { MigrateAuthorized = false }, false);
    }

    [Theory]
    [InlineData("HamgamERP")]
    [InlineData("hamgamerp")]
    [InlineData("master")]
    [InlineData("model")]
    [InlineData("msdb")]
    [InlineData("tempdb")]
    [InlineData("ApplicationDb")]
    [InlineData("Disposable_Test ")]
    public void Rejects_protected_and_ambiguous_targets(string database) =>
        Assert.Throws<InvalidOperationException>(() => LiveMigrationRunner.ValidateRequest(Valid() with { Database = database }, true));

    [Fact]
    public void Rejects_missing_identity_and_application_configuration()
    {
        Assert.Throws<InvalidOperationException>(() => LiveMigrationRunner.ValidateRequest(Valid() with { ExpectedLogin = "" }, true));
        Assert.Throws<InvalidOperationException>(() => LiveMigrationRunner.ValidateRequest(Valid() with { ExpectedServerIdentity = "" }, true));
        Assert.Throws<InvalidOperationException>(() => LiveMigrationRunner.ValidateRequest(Valid() with { ApplicationDatabase = "" }, true));
    }

    [Fact]
    public void Rejects_identity_mismatch_system_id_and_elevated_or_hidden_metadata()
    {
        var request = Valid();
        LiveMigrationRunner.ValidateObserved(request, Identity());
        foreach (var observed in new[] {
            Identity() with { Server = "OTHER" }, Identity() with { Database = "HamgamERP" },
            Identity() with { Database = "DISPOSABLE_TEST" }, Identity() with { DatabaseId = 1 },
            Identity() with { Login = "OTHER" }, Identity() with { ViewDefinition = false },
            Identity() with { Elevated = true } })
            Assert.Throws<InvalidOperationException>(() => LiveMigrationRunner.ValidateObserved(request, observed));
    }
}
