using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Data.SqlClient;
using Xunit;

public sealed class CustomerAndProductReferenceSearchSqlTests
{
    private sealed record Access(CompanyId Company) : IEffectiveContext, IEffectiveContextAccessor, IMasterDataAuthorizer
    {
        public ActorId Actor { get; } = new("tester");
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(this);
        public ValueTask<bool> IsAllowedAsync(IEffectiveContext context, MasterOperation operation, CancellationToken ct)
            => ValueTask.FromResult(true);
    }

    [Fact]
    public async Task Editable_product_details_preserve_identity_and_enforce_company_scope()
    {
        var server = Environment.GetEnvironmentVariable("HAMGAM_REFERENCE_SEARCH_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(server)) Assert.Skip("Isolated reference search SQL server opt-in required.");
        var database = "HamgamProductCode_" + Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseSqlServer($"Server={server};Database={database};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False",
                sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "product")).Options;
        await using var db = new ProductDbContext(options);
        var ct = TestContext.Current.CancellationToken;
        var owner = new Access(new("company"));
        var foreign = new Access(new("foreign"));
        var products = new EfProductStore(db);
        var master = new ProductApplicationService(owner, owner, products, new ProductIdGenerator());
        var other = new ProductApplicationService(foreign, foreign, products, new ProductIdGenerator());
        var price = new MonetaryAmount(12.5m, new("IRR"));
        var legacy = new ProductId("Legacy-کالا-🙂");
        var ownerKey = InternalIdentityKeyV1.Encode(owner.Company.Value);
        var legacyKey = InternalIdentityKeyV1.Encode(legacy.Value);
        var collisionKey = InternalIdentityKeyV1.Encode("legacy-کالا-🙂");

        try
        {
            await db.GetService<IMigrator>().MigrateAsync("20261230194723_AddFormulaSets", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO product.Products (Id,CompanyKey,Kind,DisplayName)
                VALUES ({legacyKey},{ownerKey},2,N'Legacy service'),({collisionKey},{ownerKey},2,N'Collision')
                """, ct);
            var blocked = await Assert.ThrowsAsync<SqlException>(() => db.Database.MigrateAsync(ct));
            Assert.Contains("collide within a company", blocked.Message);
            await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM product.Products WHERE Id = {collisionKey}", ct);
            await db.Database.MigrateAsync(ct);
            var existing = (await master.ReadAsync(legacy, ct)).Value!;
            Assert.Equal(legacy.Value, existing.Code);

            Assert.Equal(MasterResultCode.InvalidInput, (await master.CreateAsync(ProductKind.Good, "New Good", price, ct, new("EA"), " ")).Code);
            var created = (await master.CreateAsync(ProductKind.Good, "New Good", price, ct, new("EA"), "  SKU-%_۱  ")).Value!;
            Assert.Equal("SKU-%_۱", created.Code);
            Assert.NotEqual(created.Id.Value, created.Code);
            Assert.Equal(MasterResultCode.DuplicateCode, (await master.CreateAsync(ProductKind.Good, "Duplicate", price, ct, new("EA"), "sku-%_۱")).Code);
            Assert.Equal(MasterResultCode.Success, (await other.CreateAsync(ProductKind.Good, "Other Company", price, ct, new("EA"), "sku-%_۱")).Code);
            Assert.Equal(MasterResultCode.NotFound, (await other.UpdateCodeAsync(created.Id, created.Version, "foreign-edit", ct)).Code);
            Assert.Equal(MasterResultCode.InvalidInput, (await master.UpdateCodeAsync(created.Id, created.Version, new string('x',129), ct)).Code);
            Assert.Equal(MasterResultCode.DuplicateCode, (await master.UpdateCodeAsync(created.Id, created.Version, legacy.Value, ct)).Code);
            var updated = (await master.UpdateCodeAsync(created.Id, created.Version, "  GOODS-002 ", ct)).Value!;
            Assert.Equal("GOODS-002", updated.Code);
            Assert.Equal((created.Id, price, created.Uom), (updated.Id, updated.SalesUnitPrice, updated.Uom));
            Assert.Equal(MasterResultCode.StaleConflict, (await master.UpdateCodeAsync(created.Id, created.Version, "stale", ct)).Code);

            async Task<IReadOnlyList<Hamgam.Product.Domain.Product>> Search(ProductApplicationService service, string query)
                => (await service.PageAsync(25, null, ct, query)).Value!.Items;
            Assert.Equal(created.Id, Assert.Single(await Search(master, " goods-002 ")).Id);
            Assert.Equal(created.Id, Assert.Single(await Search(master, "new good")).Id);
            Assert.Empty(await Search(master, "sku-%_۱"));
            Assert.Empty(await Search(master, created.Id.Value));
            Assert.Empty(await Search(other, "GOODS-002"));
            Assert.Single(await Search(other, "%_۱"));

            var noMaintenance = new ProductApplicationService(owner, null, products, new ProductIdGenerator());
            Assert.Equal(MasterResultCode.Forbidden, (await noMaintenance.UpdateDetailsAsync(created.Id, updated.Version, "Denied", updated.Code, ct)).Code);
            Assert.Equal(MasterResultCode.NotFound, (await other.UpdateDetailsAsync(created.Id, updated.Version, "Foreign", updated.Code, ct)).Code);
            foreach (var invalidName in new[] { null, " ", new string('x', 201) })
                Assert.Equal(MasterResultCode.InvalidInput, (await master.UpdateDetailsAsync(created.Id, updated.Version, invalidName, updated.Code, ct)).Code);
            Assert.Equal(MasterResultCode.DuplicateCode,
                (await master.UpdateDetailsAsync(created.Id, updated.Version, "Rejected name", legacy.Value.ToLowerInvariant(), ct)).Code);
            var afterConflict = (await master.ReadAsync(created.Id, ct)).Value!;
            Assert.Equal((updated.DisplayName, updated.Code, updated.Version), (afterConflict.DisplayName, afterConflict.Code, afterConflict.Version));

            var renamed = (await master.UpdateDetailsAsync(created.Id, updated.Version, "  Legacy service  ", updated.Code, ct)).Value!;
            Assert.Equal("Legacy service", renamed.DisplayName);
            Assert.Equal(updated.Code, renamed.Code);
            Assert.Equal(2, (await Search(master, "legacy service")).Count);
            Assert.Empty(await Search(master, "new good"));
            Assert.Equal(MasterResultCode.StaleConflict,
                (await master.UpdateDetailsAsync(created.Id, updated.Version, "Stale name", "STALE-CODE", ct)).Code);

            var combined = (await master.UpdateDetailsAsync(created.Id, renamed.Version, "  کالا ویرایش‌شده  ", " COMBINED-01 ", ct)).Value!;
            Assert.Equal((created.Id, "کالا ویرایش‌شده", "COMBINED-01", price, created.Uom),
                (combined.Id, combined.DisplayName, combined.Code, combined.SalesUnitPrice, combined.Uom));
            Assert.NotEqual(renamed.Version, combined.Version);
            Assert.Equal(created.Id, Assert.Single(await Search(master, "ویرایش")).Id);
            Assert.Equal(created.Id, Assert.Single(await Search(master, "combined-01")).Id);
            Assert.Empty(await Search(master, "GOODS-002"));
            Assert.Empty(await Search(other, "ویرایش"));
            var longName = new string('N', Product.CodeLimit + 1);
            var longNamed = (await master.UpdateDetailsAsync(created.Id, combined.Version, longName, combined.Code, ct)).Value!;
            Assert.Equal(created.Id, Assert.Single(await Search(master, longName)).Id);
            Assert.Equal(longName, longNamed.DisplayName);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync(CancellationToken.None);
        }
    }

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
            (await products.SearchAsync(company, q, after, limit, ct)).Select(p => p.Id.Value).ToArray();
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
