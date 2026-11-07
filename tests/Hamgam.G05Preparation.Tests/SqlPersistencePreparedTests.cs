using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

// No connection string or database provisioning is supplied. Even removing Skip
// cannot connect until the separately reviewed disposable-target fixture exists.
public class SqlPersistencePreparedTests
{
    private const string Blocked = "Requires separately authorized disposable SQL target and reviewed schema fixture.";
    // Deliberately unconditional: no connection string, environment variable or
    // apparent approval can activate this fixture in the current batch. Future
    // implementation must verify the complete allowlist and ownership runbook.
    private static PartyDbContext OpenFixture() => throw new NotSupportedException(Blocked);
    private static PartyDbContext OpenFixture(DbCommandInterceptor interceptor) => throw new NotSupportedException(Blocked);
    private static RelationshipRow New(string id, string person) => new(new(id), new("company"), new PartyReference.Person(new(person)));
    private static void AssertDuplicate(DbUpdateException error) => Assert.Contains(Assert.IsType<SqlException>(error.InnerException).Number, new[] { 2601, 2627 });

    [Fact(Skip = Blocked)] public async Task CreatesAndReadsSameIdentity()
    {
        await using var db = OpenFixture(); var row = New("r", "p"); db.Add(row);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken); db.ChangeTracker.Clear();
        var found = await db.Set<RelationshipRow>().SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal(InternalIdentityKeyV1.Encode("r"), found.Id);
    }
    [Fact(Skip = Blocked)] public async Task DuplicatePairRejectedEvenAfterInactivation()
    {
        await using var db = OpenFixture(); var row = New("r", "p"); db.Add(row); await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.RecordTransition(row, CustomerRelationshipState.Inactive, new ActorId("a"), DateTimeOffset.UnixEpoch);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken); db.Add(New("r2", "p"));
        AssertDuplicate(await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken)));
    }
    [Fact(Skip = Blocked)] public async Task DuplicateActivePairIsRejected()
    {
        await using var db = OpenFixture(); db.Add(New("r", "p")); await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.Add(New("r2", "p"));
        AssertDuplicate(await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken)));
    }
    [Fact(Skip = Blocked)] public async Task DistinctOrdinalAndPartyKindsCanCoexist()
    {
        await using var db = OpenFixture();
        db.AddRange(New("r1", "p"), New("r2", "P"), New("r3", "p "), new RelationshipRow(new("r4"), new("company"), new PartyReference.Company(new("p"))));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        Assert.Equal(4, await db.Set<RelationshipRow>().CountAsync(TestContext.Current.CancellationToken));
    }
    [Fact(Skip = Blocked)] public async Task StaleVersionRejectsSecondTransition()
    {
        await using var seed = OpenFixture(); seed.Add(New("r", "p")); await seed.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var a = OpenFixture(); await using var b = OpenFixture();
        var one = await a.Set<RelationshipRow>().SingleAsync(TestContext.Current.CancellationToken);
        var two = await b.Set<RelationshipRow>().SingleAsync(TestContext.Current.CancellationToken);
        a.RecordTransition(one, CustomerRelationshipState.Inactive, new ActorId("a"), DateTimeOffset.UnixEpoch);
        b.RecordTransition(two, CustomerRelationshipState.Inactive, new ActorId("b"), DateTimeOffset.UnixEpoch);
        await a.SaveChangesAsync(TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => b.SaveChangesAsync(TestContext.Current.CancellationToken));
        await using var verify = OpenFixture(); Assert.Single(await verify.Set<LifecycleRow>().ToListAsync(TestContext.Current.CancellationToken));
    }
    [Fact(Skip = Blocked)] public async Task HistoryRecordsActorTimeAndSurvivesLaterTransition()
    {
        await using var db = OpenFixture(); var row = New("r", "p"); db.Add(row); await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.RecordTransition(row, CustomerRelationshipState.Inactive, new ActorId("a"), DateTimeOffset.UnixEpoch); await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.RecordTransition(row, CustomerRelationshipState.Active, new ActorId("b"), DateTimeOffset.UnixEpoch.AddMinutes(1)); await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ChangeTracker.Clear(); var facts = await db.Set<LifecycleRow>().OrderBy(x => x.Id).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, facts.Count); Assert.Equal("a", facts[0].Actor); Assert.Equal(DateTimeOffset.UnixEpoch, facts[0].At);
    }
    [Fact(Skip = Blocked)] public async Task ConcurrentDuplicateCreationCommitsAtMostOnce()
    {
        await using var a = OpenFixture(); await using var b = OpenFixture();
        a.Add(New("r1", "p")); b.Add(New("r2", "p"));
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = 0;
        async Task<bool> Save(PartyDbContext db) { if (Interlocked.Increment(ref started) == 2) ready.SetResult(); await ready.Task; try { await db.SaveChangesAsync(TestContext.Current.CancellationToken); return true; } catch (DbUpdateException error) { AssertDuplicate(error); return false; } }
        var outcomes = await Task.WhenAll(Save(a), Save(b)); Assert.Single(outcomes, x => x);
        await using var verify = OpenFixture(); Assert.Equal(1, await verify.Set<RelationshipRow>().CountAsync(TestContext.Current.CancellationToken));
    }
    [Fact(Skip = Blocked)] public async Task MigrationAppliesToAnAuthorizedEmptyDisposableDatabase()
    {
        await using var db = OpenFixture();
        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
        Assert.Empty(await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken));
        db.Add(New("migration-check", "p")); await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        db.ChangeTracker.Clear(); Assert.Single(await db.Set<RelationshipRow>().ToListAsync(TestContext.Current.CancellationToken));
        // Destructive: permitted only for the explicitly owned disposable test database.
        await db.Database.MigrateAsync("0", TestContext.Current.CancellationToken);
        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
        Assert.Empty(await db.Set<RelationshipRow>().ToListAsync(TestContext.Current.CancellationToken));
    }
    [Fact(Skip = Blocked)] public async Task DatabaseRejectsNullAndOversizedIdentityColumns()
    {
        await using var db = OpenFixture();
        var nullError = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync("INSERT INTO party.CustomerRelationships (Id, CompanyKey, PartyKind, PartyKey, State) VALUES (0x00010072, NULL, 1, 0x00010070, 0)", TestContext.Current.CancellationToken));
        Assert.Equal(515, nullError.Number);
        var lengthError = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync("INSERT INTO party.CustomerRelationships (Id, CompanyKey, PartyKind, PartyKey, State) VALUES (0x00010072, CONVERT(varbinary(max), REPLICATE('x', 259)), 1, 0x00010070, 0)", TestContext.Current.CancellationToken));
        Assert.Contains(lengthError.Number, new[] { 8152, 2628 });
    }
    [Fact(Skip = Blocked)] public async Task RolledBackTransitionLeavesNoStateOrFact()
    {
        await using var db = OpenFixture(); var row = New("r", "p"); db.Add(row); await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        db.RecordTransition(row, CustomerRelationshipState.Inactive, new ActorId("a"), DateTimeOffset.UnixEpoch);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken); await transaction.RollbackAsync(TestContext.Current.CancellationToken);
        await using var verify = OpenFixture(); Assert.Equal(CustomerRelationshipState.Active, (await verify.Set<RelationshipRow>().SingleAsync(TestContext.Current.CancellationToken)).State);
        Assert.Empty(await verify.Set<LifecycleRow>().ToListAsync(TestContext.Current.CancellationToken));
    }
    private sealed class FailHistoryInsert : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO [party].[CustomerRelationshipHistory]", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Injected history write failure.");
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
    [Fact(Skip = Blocked)] public async Task InjectedHistoryWriteFailureLeavesNoPartialState()
    {
        await using (var seed = OpenFixture()) { seed.Add(New("r", "p")); await seed.SaveChangesAsync(TestContext.Current.CancellationToken); }
        await using (var failing = OpenFixture(new FailHistoryInsert()))
        {
            var row = await failing.Set<RelationshipRow>().SingleAsync(TestContext.Current.CancellationToken);
            failing.RecordTransition(row, CustomerRelationshipState.Inactive, new ActorId("a"), DateTimeOffset.UnixEpoch);
            await Assert.ThrowsAsync<InvalidOperationException>(() => failing.SaveChangesAsync(TestContext.Current.CancellationToken));
        }
        await using var verify = OpenFixture();
        Assert.Equal(CustomerRelationshipState.Active, (await verify.Set<RelationshipRow>().SingleAsync(TestContext.Current.CancellationToken)).State);
        Assert.Empty(await verify.Set<LifecycleRow>().ToListAsync(TestContext.Current.CancellationToken));
    }
}
