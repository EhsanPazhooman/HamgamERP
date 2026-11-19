using Hamgam.Foundation.Contracts;
using Hamgam.Application.Sales;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using Xunit;

public sealed class SqlCustomerOrderMaintenanceTests
{
    private sealed class RefuseConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("offline failure injection");
    }
    private sealed class UnexpectedValidator : ICustomerOrderMaintenanceReferenceValidator
    {
        public Task<bool> ValidateAsync(DbTransaction transaction, Hamgam.Sales.Domain.CustomerOrder order, CancellationToken ct) => throw new InvalidOperationException("must not run");
    }
    [Fact] public async Task DirtyContextIsRejectedWithoutOpeningDatabaseOrRunningCallbacks()
    {
        await using var db = new SalesOrderPersistenceDesignTimeFactory().CreateDbContext([]);
        db.Add(new SalesNumberCounter { Company = InternalIdentityKeyV1.Encode("company"), LastNumber = 1 });
        var called = false; var writer = new SqlCustomerOrderMaintenance(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => writer.ExecuteAsync(new("company"), new("order"), new("version"),
            (order, ct) => { called = true; return Task.FromResult<Hamgam.Sales.Domain.CustomerOrder?>(order); },
            (tx, order, ct) => { called = true; return Task.FromResult(true); }, TestContext.Current.CancellationToken));
        Assert.False(called); Assert.Equal(System.Data.ConnectionState.Closed, db.Database.GetDbConnection().State);
        Assert.Equal(EntityState.Added, db.Entry(db.ChangeTracker.Entries<SalesNumberCounter>().Single().Entity).State);
    }
    [Fact] public async Task FailureBeforeTransactionIsTechnicalFailureRatherThanUnknown()
    {
        var options = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer("Server=unused;Database=unused").AddInterceptors(new RefuseConnection()).Options;
        await using var db = new SalesOrderPersistenceContext(options);
        var result = await new SqlCustomerOrderMaintenance(db).ExecuteAsync(new("company"), new("order"), new("version"),
            (order, ct) => throw new InvalidOperationException("must not run"),
            (tx, order, ct) => throw new InvalidOperationException("must not run"), TestContext.Current.CancellationToken);
        Assert.Equal(SqlMaintenanceStatus.TechnicalFailure, result.Status); Assert.Null(result.Order);
        Assert.Equal(System.Data.ConnectionState.Closed, db.Database.GetDbConnection().State);
    }
    [Fact] public async Task ApplicationTransactionInterfaceMapsPreConnectionFailureThroughAdapter()
    {
        var options = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer("Server=unused;Database=unused").AddInterceptors(new RefuseConnection()).Options;
        await using var db = new SalesOrderPersistenceContext(options);
        ICustomerOrderMaintenanceTransaction adapter = new SqlCustomerOrderMaintenanceAdapter(new SqlCustomerOrderMaintenance(db), new UnexpectedValidator());
        var result = await adapter.ExecuteAsync(new("company"), new("order"), new("version"),
            (order, ct) => throw new InvalidOperationException("must not run"), TestContext.Current.CancellationToken);
        Assert.Equal(CustomerOrderActionCode.TechnicalFailure, result.Code); Assert.Null(result.Order);
    }
}
