using Hamgam.Party.Persistence;
using Hamgam.Party.Domain;
using Hamgam.Foundation.Contracts;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class PersistenceMappingTests
{
    [Fact] public void SqlServerModelHasAllStatesUniquePairAndConcurrencyToken()
    {
        var options = OfflinePartyContext.Options();
        using var context = new PartyDbContext(options);
        var entity = context.Model.FindEntityType(typeof(RelationshipRow))!;
        var index = Assert.Single(entity.GetIndexes(), x => x.IsUnique);
        Assert.Equal(new[] { "CompanyKey", "PartyKind", "PartyKey" }, index.Properties.Select(x => x.Name));
        Assert.Null(index.GetFilter());
        Assert.True(entity.FindProperty("Version")!.IsConcurrencyToken);
        Assert.Equal(258, entity.FindProperty("CompanyKey")!.GetMaxLength());
        Assert.Equal(258, entity.FindProperty("PartyKey")!.GetMaxLength());
        Assert.NotNull(context.Model.FindEntityType(typeof(LifecycleRow)));
        Assert.Equal("party", entity.GetSchema());
        Assert.Equal("varbinary(258)", entity.FindProperty("Id")!.GetColumnType());
        Assert.Equal("varbinary(258)", entity.FindProperty("CompanyKey")!.GetColumnType());
        Assert.False(entity.FindProperty("PartyKey")!.IsNullable);
        Assert.Equal("Id", Assert.Single(entity.FindPrimaryKey()!.Properties).Name);
        var history = context.Model.FindEntityType(typeof(LifecycleRow))!;
        Assert.Equal("varbinary(258)", history.FindProperty("RelationshipId")!.GetColumnType());
        Assert.Equal(DeleteBehavior.Restrict, Assert.Single(history.GetForeignKeys()).DeleteBehavior);
    }

    private static PartyDbContext Context() => new(OfflinePartyContext.Options());
    private static RelationshipRow Row() => new(new("r"), new("c"), new PartyReference.Person(new("p")));

    [Fact] public void BinaryKeysAreDefensiveCopies()
    {
        var row = Row(); var original = row.CompanyKey; var altered = row.CompanyKey; altered[0] ^= 1;
        Assert.Equal(original, row.CompanyKey);
        using var context = Context(); context.Attach(row);
        var snapshot = context.Entry(row).Property(x => x.CompanyKey).OriginalValue;
        Assert.NotSame(context.Entry(row).Property(x => x.CompanyKey).CurrentValue, snapshot);
        context.RecordTransition(row, CustomerRelationshipState.Inactive, new ActorId("a"), DateTimeOffset.UnixEpoch);
        var history = Assert.Single(context.ChangeTracker.Entries<LifecycleRow>()).Entity;
        var id = history.RelationshipId; id[0] ^= 1;
        Assert.Equal(row.Id, history.RelationshipId);
    }

    [Theory]
    [InlineData("CompanyKey")]
    [InlineData("PartyKey")]
    [InlineData("PartyKind")]
    public void ParticipantModificationIsRejectedBeforeDatabaseAccess(string property)
    {
        using var context = Context(); var row = Row(); context.Attach(row);
        context.Entry(row).Property(property).IsModified = true;
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }
    [Fact] public void InPlaceTrackedBinaryChangeIsDetectedAndRejected()
    {
        using var context = Context(); var row = Row(); context.Attach(row);
        context.Entry(row).Property(x => x.CompanyKey).CurrentValue[2] ^= 1;
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    [Theory]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task HistoryModificationIsRejectedOnSyncAndAsyncPaths(EntityState state)
    {
        using var context = Context(); var row = Row(); context.Attach(row);
        context.RecordTransition(row, CustomerRelationshipState.Inactive, new ActorId("a"), DateTimeOffset.UnixEpoch);
        var fact = Assert.Single(context.ChangeTracker.Entries<LifecycleRow>());
        fact.Property(x => x.Id).CurrentValue = 123;
        fact.Property(x => x.Id).IsTemporary = false;
        fact.State = state;
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact] public async Task DeletingRelationshipIsRejectedOnBothPaths()
    {
        using var context = Context(); var row = Row(); context.Attach(row); context.Remove(row);
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
        await Assert.ThrowsAsync<InvalidOperationException>(() => context.SaveChangesAsync(TestContext.Current.CancellationToken));
    }

    [Fact] public void InvalidTransitionsProduceNoFact()
    {
        using var context = Context(); var row = Row(); context.Attach(row);
        Assert.Throws<InvalidOperationException>(() => context.RecordTransition(row, CustomerRelationshipState.Active, new ActorId("a"), DateTimeOffset.UnixEpoch));
        Assert.Empty(context.ChangeTracker.Entries<LifecycleRow>());
    }
}
