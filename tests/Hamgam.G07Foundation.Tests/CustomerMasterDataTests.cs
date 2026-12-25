using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Hamgam.Party.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

public sealed class CustomerMasterDataTests
{
    [Fact]
    public void Required_fields_and_type_specific_identifiers_are_validated()
    {
        Assert.Throws<ArgumentException>(() => new CustomerMasterData(" ", "C", "Person", null, null, null));
        Assert.Throws<ArgumentException>(() => new CustomerMasterData("N", " ", "Person", null, null, null));
        Assert.Throws<ArgumentException>(() => new CustomerMasterData("N", "C", "Other", null, null, null));
        Assert.Throws<ArgumentException>(() => new CustomerMasterData("N", "C", "Person", null, null, "01234567890"));
        Assert.Throws<ArgumentException>(() => new CustomerMasterData("N", "C", "Company", null, null, "0123456789"));
        Assert.Throws<ArgumentException>(() => new CustomerMasterData("N", "C", "Person", null, null, "012345678X"));
        var person = new CustomerMasterData(" N ", " C ", "Person", "\u06f0\u0669\u06f1", "line 1\nline 2", "\u06f0\u0661\u06f2\u0663\u06f4\u0665\u06f6\u0667\u06f8\u0669");
        Assert.Equal("091", person.Phone);
        Assert.Equal("0123456789", person.NationalIdentifier);
        Assert.Equal("line 1\nline 2", person.Address);
        Assert.Equal("C", person.Code);
        Assert.Null(new CustomerMasterData("N", "C", "Company", null, null, null).NationalIdentifier);
    }

    [Fact]
    public async Task Migration_crud_search_and_order_selection_preserve_identity_and_lifecycle()
    {
        var server = Environment.GetEnvironmentVariable("HAMGAM_REFERENCE_SEARCH_SQL_SERVER");
        if (string.IsNullOrWhiteSpace(server)) Assert.Skip("Isolated SQL server opt-in required.");
        var catalog = "HamgamCustomerMaster_" + Guid.NewGuid().ToString("N");
        var options = new DbContextOptionsBuilder<PartyDbContext>().UseSqlServer($"Server={server};Database={catalog};Integrated Security=True;Encrypt=True;TrustServerCertificate=True;Pooling=False", sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "party")).Options;
        await using var db = new PartyDbContext(options);
        var ct = TestContext.Current.CancellationToken;
        var company = new CompanyId("company");
        var foreign = new CompanyId("foreign");
        var key = InternalIdentityKeyV1.Encode("Legacy-01");
        try
        {
            await db.GetService<IMigrator>().MigrateAsync("20261124135619_AddRelationshipDisplayName", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO party.CustomerRelationships (Id,CompanyKey,PartyKind,PartyKey,State,DisplayName) VALUES ({key},{InternalIdentityKeyV1.Encode(company.Value)},1,{InternalIdentityKeyV1.Encode("legacy-person")},0,N'Legacy')", ct);
            await db.Database.MigrateAsync(ct);
            var master = new CustomerMasterStore(db);
            var legacy = await master.FindAsync(company, new("Legacy-01"), ct);
            Assert.NotNull(legacy); Assert.Equal("Legacy-01", legacy.CustomerCode); Assert.Equal(1, legacy.PartyKind); Assert.Null(legacy.Phone);
            var data = new CustomerMasterData("Acme", "EDIT-01", "Company", "00123", "address", "01234567890");
            var row = await master.CreateAsync(company, data, ct);
            var id = new CustomerRelationshipId(InternalIdentityKeyV1.Decode(row.Id));
            Assert.NotEqual(data.Code, id.Value);
            Assert.Equal("00123", row.Phone);
            Assert.Equal("01234567890", row.NationalIdentifier);
            Assert.Single(await master.ActiveCustomers(company, "cMe").ToListAsync(ct));
            Assert.Single(await master.ActiveCustomers(company, "edit").ToListAsync(ct));
            await master.CreateAsync(foreign, data, ct);
            await using (var duplicateDb = new PartyDbContext(options))
                await Assert.ThrowsAsync<DbUpdateException>(() => new CustomerMasterStore(duplicateDb).CreateAsync(company, new("Duplicate", "edit-01", "Person", null, null, null), ct));
            var version = Convert.ToBase64String(row.Version);
            await master.UpdateAsync(row, new("Updated", "NEW-01", "Company", "00001", "new address", null), version, ct);
            Assert.Equal("NEW-01", row.CustomerCode);
            Assert.Equal("00001", row.Phone);
            Assert.Null(row.NationalIdentifier);
            Assert.Equal(id.Value, InternalIdentityKeyV1.Decode(row.Id));
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => master.UpdateAsync(row, data, version, ct));
            await Assert.ThrowsAsync<ArgumentException>(() => master.UpdateAsync(row, new("Wrong", "NEW-01", "Person", null, null, null), Convert.ToBase64String(row.Version), ct));
            var references = new EfCustomerRelationshipStore(db);
            Assert.Empty(await references.PageActiveAsync(company, "EDIT-01", null, 25, ct));
            Assert.Equal(id, Assert.Single(await references.PageActiveAsync(company, "new-01", null, 25, ct)).Id);
            Assert.Equal(id, Assert.Single(await references.PageActiveAsync(company, "dated", null, 25, ct)).Id);
            Assert.Single(await master.ActiveCustomers(company, "").OrderBy(x => x.CustomerCode).Skip(1).Take(1).ToListAsync(ct));
            db.RecordTransition(row, CustomerRelationshipState.Inactive, new("actor"), DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(ct);
            Assert.Empty(await references.PageActiveAsync(company, "NEW-01", null, 25, ct));
            var retained = await references.FindByIdAsync(company, id, ct);
            Assert.NotNull(retained); Assert.Equal(CustomerRelationshipState.Inactive, retained.State); Assert.Single(retained.History);
            Assert.Equal("NEW-01", retained.CustomerCode);
        }
        finally { await db.Database.EnsureDeletedAsync(CancellationToken.None); }
    }
}
