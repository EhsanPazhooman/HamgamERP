using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

public sealed class CustomerOrderRecoveryInputTests
{
    [Fact] public async Task DuplicateLineIdsAreRejectedBeforeAnyDatabaseAccess()
    {
        var options = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer("Server=unused;Database=unused").Options;
        await using var context = new SalesOrderPersistenceContext(options);
        var creator = new SqlCustomerOrderCreator(context);
        var line = new CustomerOrderLine(new("line"), new("product"), new Quantity(1, new UomId("unit")));
        await Assert.ThrowsAsync<ArgumentException>(() => creator.RecoverAsync(new("company"), new("relationship"), [line, line], "key", TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ArgumentException>(() => creator.CreateAsync(new("company"), new("order"), new("relationship"), [line, line], "key", _ => Task.FromResult(true), TestContext.Current.CancellationToken));
        Assert.Equal(System.Data.ConnectionState.Closed, context.Database.GetDbConnection().State);
    }
}
