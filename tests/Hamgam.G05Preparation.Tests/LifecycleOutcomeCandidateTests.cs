using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class LifecycleOutcomeCandidateTests
{
    private static readonly CompanyId Company = new("company");
    private static readonly ActorId Actor = new("actor");
    private static readonly LifecycleRequest Request = new(new("id"), CustomerRelationshipState.Inactive, new("version"));
    private static PartyDbContext Context() => new(OfflinePartyContext.Options());
    [Fact] public void ScopeEncodesEveryAuthorizedBoundaryAndExactCodeUnits()
    {
        var scope = LifecycleIdentityCodec.Scope(Company, Actor, "key", Request);
        Assert.Equal(scope, LifecycleIdentityCodec.Scope(Company, Actor, "key", Request));
        Assert.NotEqual(scope, LifecycleIdentityCodec.Scope(new("other"), Actor, "key", Request));
        Assert.NotEqual(scope, LifecycleIdentityCodec.Scope(Company, new("other"), "key", Request));
        Assert.NotEqual(scope, LifecycleIdentityCodec.Scope(Company, Actor, "other", Request));
        Assert.NotEqual(scope, LifecycleIdentityCodec.Scope(Company, Actor, "key", Request with { Id = new("other") }));
        Assert.NotEqual(scope, LifecycleIdentityCodec.Scope(Company, Actor, "key", Request with { Target = CustomerRelationshipState.Active }));
        Assert.NotEqual(LifecycleIdentityCodec.Scope(Company, Actor, "\ud800", Request), LifecycleIdentityCodec.Scope(Company, Actor, "\ufffd", Request));
    }
    [Fact] public void FullCanonicalRequestBindsTargetAndExpectedVersion()
    {
        var canonical = LifecycleIdentityCodec.Request(Request);
        Assert.Equal(canonical, LifecycleIdentityCodec.Request(Request));
        Assert.NotEqual(canonical, LifecycleIdentityCodec.Request(Request with { ExpectedVersion = new("another") }));
        Assert.NotEqual(canonical, LifecycleIdentityCodec.Request(Request with { Target = CustomerRelationshipState.Active }));
        Assert.Throws<ArgumentOutOfRangeException>(() => LifecycleIdentityCodec.Request(Request with { Target = (CustomerRelationshipState)99 }));
    }
    [Fact] public void OutcomeModelKeepsFullBytesAndRejectsTrackedRewriting()
    {
        using var db = Context(); var model = db.Model.FindEntityType(typeof(LifecycleOutcomeRow))!;
        Assert.Equal("varbinary(max)", model.FindProperty(nameof(LifecycleOutcomeRow.Scope))!.GetColumnType());
        Assert.Equal("varbinary(max)", model.FindProperty(nameof(LifecycleOutcomeRow.Request))!.GetColumnType());
        Assert.Equal("varbinary(max)", model.FindProperty(nameof(LifecycleOutcomeRow.Outcome))!.GetColumnType());
        byte[] input = [1, 2]; var row = new LifecycleOutcomeRow(input, input, input, "actor", DateTimeOffset.UnixEpoch);
        input[0] = 9; var output = row.Scope; output[0] = 8; Assert.Equal(new byte[] { 1, 2 }, row.Scope);
        db.Entry(row).Property(x => x.Id).CurrentValue = 123; db.Attach(row); db.Entry(row).Property(x => x.Actor).IsModified = true;
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
    }
    [Fact] public void WindowPrecedesHistoryJoinAndReconstructionPreservesAllFacts()
    {
        using var db = Context(); var store = new EfCustomerRelationshipStore(db);
        var sql = store.WithHistory(store.ListQuery(Company, null, 1)).ToQueryString();
        Assert.Contains("TOP", sql); Assert.Contains("LEFT JOIN", sql);
        Assert.True(sql.IndexOf("TOP", StringComparison.Ordinal) < sql.IndexOf("LEFT JOIN", StringComparison.Ordinal));
        Assert.True(sql.IndexOf("ORDER BY SUBSTRING", StringComparison.Ordinal) < sql.IndexOf("LEFT JOIN", StringComparison.Ordinal));
        var ids = new[] { "b", "aa", "a ", "a", "A" };
        Assert.Equal(new[] { "A", "a", "a ", "aa", "b" }, ids.OrderBy(x => x, StringComparer.Ordinal));
        var row = new RelationshipRow(new("A"), Company, new PartyReference.Person(new("p"))); db.Attach(row);
        var facts = new List<RelationshipWithFact>();
        for (var i = 0; i < 8; i++)
        {
            var state = i % 2 == 0 ? CustomerRelationshipState.Inactive : CustomerRelationshipState.Active;
            db.RecordTransition(row, state, Actor, DateTimeOffset.UnixEpoch.AddDays(i));
            var entry = db.ChangeTracker.Entries<LifecycleRow>().Single(x => x.State == EntityState.Added);
            entry.Property(x => x.Id).CurrentValue = i + 1; entry.Property(x => x.Id).IsTemporary = false;
            facts.Add(new(row, entry.Entity)); db.ChangeTracker.DetectChanges(); db.ChangeTracker.AcceptAllChanges();
        }
        var reconstructed = Assert.Single(EfCustomerRelationshipStore.MapRows(facts.AsEnumerable().Reverse()));
        Assert.Equal(8, reconstructed.History.Count); Assert.Equal(Enumerable.Range(0, 8).Select(i => DateTimeOffset.UnixEpoch.AddDays(i)), reconstructed.History.Select(x => x.At));
    }
    [Fact] public void OutcomeSnapshotRoundTripsOriginalHistoryAndVersion()
    {
        var original = new CustomerRelationship(new("id"), new PartyReference.Person(new("person")), Company).Inactivate(Actor, TimeProvider.System);
        var outcome = new LifecycleOutcome(LifecycleOutcomeCode.Success, new(original, new("original-version")));
        var copy = LifecycleOutcomeCodec.Decode(LifecycleOutcomeCodec.Encode(outcome));
        Assert.Equal(LifecycleOutcomeCode.Success, copy.Code); Assert.Equal("original-version", copy.Result!.Version.OpaqueValue);
        Assert.Equal(original.Id, copy.Result.Relationship.Id); Assert.Equal(original.Party, copy.Result.Relationship.Party);
        Assert.Equal(original.History, copy.Result.Relationship.History); Assert.Equal(Actor, Assert.Single(copy.Result.Relationship.History).Actor);
        Assert.Equal(LifecycleOutcomeCode.StaleConflict, LifecycleOutcomeCodec.Decode(LifecycleOutcomeCodec.Encode(new(LifecycleOutcomeCode.StaleConflict))).Code);
    }
}
