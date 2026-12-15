using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

public sealed class CustomerCreateIntentStoreTests
{
    [Fact]
    public async Task IntentLookupRequiresAnOpenSerializableTransactionBeforeAnySql()
    {
        var options = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer("Server=unused;Database=unused").Options;
        await using var db = new SalesOrderPersistenceContext(options);
        var store = new CustomerCreateIntentStore(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.LockAsync([1],new byte[32],TestContext.Current.CancellationToken));
        Assert.Equal(System.Data.ConnectionState.Closed,db.Database.GetDbConnection().State);
    }
}
