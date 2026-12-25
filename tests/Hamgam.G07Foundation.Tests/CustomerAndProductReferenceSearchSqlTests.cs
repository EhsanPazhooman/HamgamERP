using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

public sealed class CustomerAndProductReferenceSearchSqlTests
{
    [Fact]
    public async Task Partial_exact_name_and_case_insensitive_searches_are_scoped_and_paged_in_sql()
    {
        var server = Environment.GetEnvironmentVariable("HAMGAM_REFERENCE_SEARCH_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(server)) Assert.Skip("Isolated reference search SQL server opt-in required.");
        var catalog = "HamgamReferenceSearch_" + Guid.NewGuid().ToString("N");
        var connection = $"Server={server};Database={catalog};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False";
        DbContextOptions<T> Options<T>(string schema) where T : DbContext =>
            new DbContextOptionsBuilder<T>().UseSqlServer(connection, sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", schema)).Options;
        await using var productDb = new ProductDbContext(Options<ProductDbContext>("product"));
        await using var partyDb = new PartyDbContext(Options<PartyDbContext>("party"));
        var ct = TestContext.Current.CancellationToken;
        var company = new CompanyId("fixture");
        var foreign = new CompanyId("foreign");
        var products = new EfProductStore(productDb);
        var customers = new EfCustomerRelationshipStore(partyDb);

        async Task Seed(string suffix, string name, CompanyId owner)
        {
            Assert.True(await products.TryCreateAsync(new(new("PR-" + suffix), owner, ProductKind.Good, name, new(10, new("IRR")), uom: new("EA")), ct));
            Assert.Equal(CreateRelationshipStoreResult.Created, await customers.TryCreateAsync(new(new("CR-" + suffix), new PartyReference.Company(new("party-" + suffix)), owner, name), ct));
        }

        async Task<string[]> ProductIds(string q, ProductId? after = null, int limit = 25) =>
            (await products.SearchByDisplayNameAsync(company, q, after, limit, ct)).Select(p => p.Id.Value).ToArray();
        async Task<string[]> CustomerIds(string q, CustomerRelationshipId? after = null, int limit = 25) =>
            (await customers.PageActiveAsync(company, q, after, limit, ct)).Select(c => c.Id.Value).ToArray();

        try
        {
            await productDb.Database.MigrateAsync(ct);
            await partyDb.Database.MigrateAsync(ct);

            for (var i = 0; i < 30; i++)
            {
                var id = $"AA-{i:D3}";
                Assert.True(await products.TryCreateAsync(new(new(id), company, ProductKind.Good, "Filler", new(10, new("IRR")), uom: new("EA")), ct));
                Assert.Equal(CreateRelationshipStoreResult.Created, await customers.TryCreateAsync(new(new(id), new PartyReference.Company(new(id)), company, "Filler"), ct));
            }
            await Seed("001", "Acme Alpha", company);
            await Seed("002", "Beta", company);
            await Seed("003", "شرکت نمونه", company);
            await Seed("004", "Foreign match", foreign);
            await Seed("005", "Inactive Customer", company);
            await Seed("کد-۱۲", "Unicode code", company);
            await Seed("literal%_", "Literal code", company);
            var inactiveKey = InternalIdentityKeyV1.Encode("CR-005");
            var inactive = await partyDb.Set<RelationshipRow>().SingleAsync(row => row.Id == inactiveKey, ct);
            partyDb.RecordTransition(inactive, CustomerRelationshipState.Inactive, new("test-actor"), DateTimeOffset.UtcNow);
            await partyDb.SaveChangesAsync(ct);

            Assert.All(await products.ListAsync(company, null, 25, ct), row => Assert.StartsWith("AA-", row.Id.Value));
            Assert.All(await customers.PageActiveAsync(company, "", null, 25, ct), row => Assert.StartsWith("AA-", row.Id.Value));
            Assert.Equal(new[] { "PR-001", "PR-002" }, await ProductIds("pr", limit: 2));
            Assert.Equal(new[] { "CR-001", "CR-002" }, await CustomerIds("cr", limit: 2));
            Assert.Equal(new[] { "PR-003", "PR-005" }, await ProductIds("pR", new("PR-002"), 2));
            Assert.Equal(new[] { "CR-003", "CR-literal%_" }, await CustomerIds("Cr", new("CR-002"), 2));

            Assert.Equal(new[] { "PR-002" }, await ProductIds("PR-002"));
            Assert.Equal(new[] { "CR-002" }, await CustomerIds("cr-002"));
            Assert.Equal(new[] { "PR-001" }, await ProductIds("aLpHa"));
            Assert.Equal(new[] { "CR-001" }, await CustomerIds("ACME"));
            Assert.Equal(new[] { "PR-003" }, await ProductIds("نمونه"));
            Assert.Equal(new[] { "CR-003" }, await CustomerIds("شرکت"));
            Assert.Equal(new[] { "PR-کد-۱۲" }, await ProductIds("کد-۱"));
            Assert.Equal(new[] { "CR-کد-۱۲" }, await CustomerIds("کد-۱"));
            Assert.Equal(new[] { "PR-literal%_" }, await ProductIds("%_"));
            Assert.Equal(new[] { "CR-literal%_" }, await CustomerIds("%_"));
            Assert.Empty(await ProductIds("PR-004"));
            Assert.Empty(await CustomerIds("CR-004"));
            Assert.Empty(await CustomerIds("CR-005"));
        }
        finally
        {
            await productDb.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }
}
