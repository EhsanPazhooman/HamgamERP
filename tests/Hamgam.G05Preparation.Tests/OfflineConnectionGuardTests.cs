using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class OfflineConnectionGuardTests
{
    [Fact] public void SyncOpenAndIncorrectAddedStateAreBlockedBeforeProviderConnection()
    {
        using var db = OfflinePartyContext.Create();
        var ex = Assert.Throws<InvalidOperationException>(() => db.Database.OpenConnection());
        Assert.Contains("prohibited", ex.Message);
        db.Add(new LifecycleOutcomeRow([1], [2], [3], "actor", DateTimeOffset.UnixEpoch));
        var added = Assert.Throws<InvalidOperationException>(() => db.SaveChanges()); Assert.Contains("prohibited", added.Message);
    }
    [Fact] public async Task AsyncOpenAndAddedStateAreBlockedBeforeProviderConnection()
    {
        using var db = OfflinePartyContext.Create();
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => db.Database.OpenConnectionAsync(TestContext.Current.CancellationToken)); Assert.Contains("prohibited", ex.Message);
        db.Add(new LifecycleOutcomeRow([1], [2], [3], "actor", DateTimeOffset.UnixEpoch));
        var added = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken)); Assert.Contains("prohibited", added.Message);
    }
    [Fact] public void ModifiedAndUnchangedFixturesDoNotOpenConnections()
    {
        using var db = OfflinePartyContext.Create(); var row = new RelationshipRow(new("r"), new("c"), new PartyReference.Person(new("p"))); db.Attach(row);
        Assert.Equal(0, db.SaveChanges());
        db.Entry(row).Property(x => x.PartyKind).IsModified = true;
        var ex = Assert.Throws<InvalidOperationException>(() => db.SaveChanges()); Assert.Contains("immutable", ex.Message);
    }
}
