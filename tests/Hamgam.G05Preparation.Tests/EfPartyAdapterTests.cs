using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class EfPartyAdapterTests
{
    private static PartyDbContext Context() => new(OfflinePartyContext.Options());
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MappingPreservesTypedParticipantsAndBinaryIdentity(bool companyParty)
    {
        PartyReference party = companyParty ? new PartyReference.Company(new("é")) : new PartyReference.Person(new("é"));
        var row = new RelationshipRow(new("long-id"), new("company"), party);
        var entity = PartyRowMapper.ToDomain(row, []);
        Assert.Equal("long-id", entity.Id.Value); Assert.Equal("company", entity.Company.Value); Assert.Equal(party, entity.Party);
        Assert.Equal(entity.Id.Value, InternalIdentityKeyV1.Decode(row.Id)); Assert.Empty(entity.History);
    }
    [Fact] public void MappingReconstructsAttributedHistoryAndStableIdentity()
    {
        using var db = Context(); var row = new RelationshipRow(new("r"), new("c"), new PartyReference.Person(new("p"))); db.Attach(row);
        db.RecordTransition(row, CustomerRelationshipState.Inactive, new("actor"), DateTimeOffset.UnixEpoch);
        var fact = Assert.Single(db.ChangeTracker.Entries<LifecycleRow>()).Entity;
        var mapped = PartyRowMapper.ToDomain(row, [fact]);
        Assert.Equal("r", mapped.Id.Value); Assert.Equal(CustomerRelationshipState.Inactive, mapped.State);
        Assert.Equal(new LifecycleChange(CustomerRelationshipState.Inactive, new("actor"), DateTimeOffset.UnixEpoch), Assert.Single(mapped.History));
        Assert.Throws<ArgumentException>(() => PartyRowMapper.ToDomain(row, []));
    }
    [Fact] public void QuerySqlEnforcesCompanyKindAndBoundedOrdinalOrderWithoutConnection()
    {
        using var db = Context(); var store = new EfCustomerRelationshipStore(db);
        var id = store.ById(new("scope"), new("id")).ToQueryString();
        var person = store.ByParty(new("scope"), new PartyReference.Person(new("p"))).ToQueryString();
        var company = store.ByParty(new("scope"), new PartyReference.Company(new("p"))).ToQueryString();
        var list = store.ListQuery(new("scope"), CustomerRelationshipState.Inactive, 5).ToQueryString();
        Assert.Contains("[CompanyKey] =", id); Assert.Contains("[Id] =", id);
        Assert.Contains("[CompanyKey] =", person); Assert.Contains("[PartyKind] =", person); Assert.Contains("[PartyKey] =", person);
        Assert.NotEqual(person, company);
        Assert.Contains("TOP", list); Assert.Contains("[CompanyKey] =", list); Assert.Contains("[State] =", list); Assert.Contains("ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]", list);
        Assert.Throws<ArgumentOutOfRangeException>(() => store.ListQuery(new("scope"), null, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.ListQuery(new("scope"), null, 101));
    }
    [Fact] public void QueriesAreNoTrackingAndInputsAreCopied()
    {
        using var db = Context(); var store = new EfCustomerRelationshipStore(db);
        var query = store.ById(new("scope"), new("id"));
        Assert.Contains("AsNoTracking", query.Expression.ToString());
        var row = new RelationshipRow(new("r"), new("c"), new PartyReference.Person(new("p")));
        var key = row.PartyKey; key[2] ^= 1; Assert.Equal("p", InternalIdentityKeyV1.Decode(row.PartyKey));
    }
    [Fact] public async Task PrimitiveRejectsStaleAndSameStateBeforeAnyDatabaseAccess()
    {
        using var db = Context(); var row = new RelationshipRow(new("r"), new("c"), new PartyReference.Person(new("p"))); db.Attach(row);
        db.Entry(row).Property(x => x.Version).CurrentValue = [1, 2];
        var primitive = new EfLifecyclePrimitive(db);
        Assert.Equal(LifecycleSaveResult.StaleConflict, await primitive.TransitionAsync(row, [2], CustomerRelationshipState.Inactive, new("a"), DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken));
        Assert.Equal(LifecycleSaveResult.InvalidState, await primitive.TransitionAsync(row, [1, 2], CustomerRelationshipState.Active, new("a"), DateTimeOffset.UnixEpoch, TestContext.Current.CancellationToken));
        Assert.Empty(db.ChangeTracker.Entries<LifecycleRow>()); Assert.Equal(CustomerRelationshipState.Active, row.State);
    }
    [Fact] public void RestoreRejectsInconsistentOrForeignHistory()
    {
        using var db = Context(); var row = new RelationshipRow(new("r"), new("c"), new PartyReference.Person(new("p"))); db.Attach(row);
        db.RecordTransition(row, CustomerRelationshipState.Inactive, new("a"), DateTimeOffset.UnixEpoch);
        var fact = Assert.Single(db.ChangeTracker.Entries<LifecycleRow>()).Entity;
        var other = new RelationshipRow(new("other"), new("c"), new PartyReference.Person(new("p")));
        Assert.Throws<InvalidOperationException>(() => PartyRowMapper.ToDomain(other, [fact]));
        Assert.Throws<ArgumentException>(() => CustomerRelationship.Restore(new("r"), new PartyReference.Person(new("p")), new("c"), CustomerRelationshipState.Active, [new(CustomerRelationshipState.Active, new("a"), DateTimeOffset.UnixEpoch)]));
    }
    [Fact] public void HostContainsNoFakeOrProviderRegistration()
    {
        var root = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(root, "HamgamERP.sln"))) root = Directory.GetParent(root)!.FullName;
        var host = File.ReadAllText(Path.Combine(root, "src", "Host", "Hamgam.ApiHost", "Program.cs"));
        Assert.Contains("Status503ServiceUnavailable", host); Assert.DoesNotContain("PartyLifecycleService", host); Assert.DoesNotContain("EfCustomerRelationshipStore", host);
    }
    [Fact] public void MappingOrdersMultipleFactsAndPreservesOriginalAttribution()
    {
        using var db = Context(); var row = new RelationshipRow(new("r"), new("c"), new PartyReference.Person(new("p"))); db.Attach(row);
        db.RecordTransition(row, CustomerRelationshipState.Inactive, new("first"), DateTimeOffset.UnixEpoch);
        var first = Assert.Single(db.ChangeTracker.Entries<LifecycleRow>());
        first.Property(x => x.Id).CurrentValue = 1; first.Property(x => x.Id).IsTemporary = false;
        db.ChangeTracker.DetectChanges(); db.ChangeTracker.AcceptAllChanges();
        db.RecordTransition(row, CustomerRelationshipState.Active, new("second"), DateTimeOffset.UnixEpoch.AddDays(1));
        var second = db.ChangeTracker.Entries<LifecycleRow>().Single(x => x.State == EntityState.Added);
        second.Property(x => x.Id).CurrentValue = 2; second.Property(x => x.Id).IsTemporary = false;
        var mapped = PartyRowMapper.ToDomain(row, [second.Entity, first.Entity]);
        Assert.Equal(CustomerRelationshipState.Active, mapped.State); Assert.Equal("r", mapped.Id.Value);
        Assert.Equal(new[] { "first", "second" }, mapped.History.Select(x => x.Actor.Value));
        Assert.Equal(DateTimeOffset.UnixEpoch, mapped.History[0].At); Assert.Equal(DateTimeOffset.UnixEpoch.AddDays(1), mapped.History[1].At);
    }
    [Fact] public void JoinedQueriesIncludeScopeHistoryAndBoundedWindowOffline()
    {
        using var db = Context(); var store = new EfCustomerRelationshipStore(db);
        var scoped = store.WithHistory(store.ById(new("scope"), new("id"))).ToQueryString();
        var list = store.WithHistory(store.ListQuery(new("scope"), CustomerRelationshipState.Active, 3)).ToQueryString();
        Assert.Contains("LEFT JOIN", scoped); Assert.Contains("[CompanyKey] =", scoped); Assert.Contains("[CustomerRelationshipHistory]", scoped);
        Assert.Contains("LEFT JOIN", list); Assert.Contains("TOP", list); Assert.Contains("ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]", list);
        Assert.True(list.IndexOf("WHERE [CompanyKey]", StringComparison.Ordinal) < list.IndexOf("ORDER BY SUBSTRING", StringComparison.Ordinal));
        Assert.Empty(db.ChangeTracker.Entries());
    }
    [Fact] public void JoinedMappingPreservesEmptyHistoryAndOrdinalOutput()
    {
        var ids = new[] { "b", "aa", "a ", "a", "A" };
        var rows = ids.Select(id => new RelationshipWithFact(new RelationshipRow(new(id), new("c"), new PartyReference.Person(new("p"))), null));
        var mapped = EfCustomerRelationshipStore.MapRows(rows);
        Assert.Equal(new[] { "A", "a", "a ", "aa", "b" }, mapped.Select(x => x.Id.Value));
        Assert.All(mapped, x => Assert.Empty(x.History));
        var encoded = ids.OrderBy(id => InternalIdentityKeyV1.Encode(id).Skip(2).ToArray(), Comparer<byte[]>.Create((x,y) => x.AsSpan().SequenceCompareTo(y)));
        Assert.Equal(ids.OrderBy(x => x, StringComparer.Ordinal), encoded);
    }
    [Fact] public void JoinedMappingCombinesUnorderedFactsWithCurrentState()
    {
        using var db = Context(); var row = new RelationshipRow(new("r"), new("c"), new PartyReference.Person(new("p"))); db.Attach(row);
        db.RecordTransition(row, CustomerRelationshipState.Inactive, new("first"), DateTimeOffset.UnixEpoch);
        var first = Assert.Single(db.ChangeTracker.Entries<LifecycleRow>()); first.Property(x => x.Id).CurrentValue = 1; first.Property(x => x.Id).IsTemporary = false;
        db.ChangeTracker.DetectChanges(); db.ChangeTracker.AcceptAllChanges();
        db.RecordTransition(row, CustomerRelationshipState.Active, new("second"), DateTimeOffset.UnixEpoch.AddDays(1));
        var second = db.ChangeTracker.Entries<LifecycleRow>().Single(x => x.State == EntityState.Added); second.Property(x => x.Id).CurrentValue = 2; second.Property(x => x.Id).IsTemporary = false;
        var result = Assert.Single(EfCustomerRelationshipStore.MapRows([new(row, second.Entity), new(row, first.Entity)]));
        Assert.Equal(CustomerRelationshipState.Active, result.State); Assert.Equal(new[] { "first", "second" }, result.History.Select(x => x.Actor.Value));
    }
    [Fact] public void PreparedTransitionStagesStateAndFactWithoutSavingOrIdempotency()
    {
        using var db = Context(); var row = new RelationshipRow(new("r"), new("c"), new PartyReference.Person(new("p"))); db.Attach(row);
        db.Entry(row).Property(x => x.Version).CurrentValue = [4]; db.ChangeTracker.DetectChanges(); db.ChangeTracker.AcceptAllChanges();
        var result = new EfLifecyclePrimitive(db).Prepare(row, [4], CustomerRelationshipState.Inactive, new("actor"), DateTimeOffset.UnixEpoch);
        Assert.Equal(LifecyclePreparationResult.Prepared, result); Assert.Equal(CustomerRelationshipState.Inactive, row.State);
        var fact = Assert.Single(db.ChangeTracker.Entries<LifecycleRow>()).Entity; Assert.Equal("actor", fact.Actor); Assert.Equal(DateTimeOffset.UnixEpoch, fact.At);
        Assert.DoesNotContain(typeof(Hamgam.Party.Contracts.IPartyLifecycleTransaction), typeof(EfLifecyclePrimitive).GetInterfaces());
    }
}
