using Hamgam.Foundation.Contracts;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using Xunit;

public sealed class CoordinatedCustomerOrderCreatorTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("company")));
    }
    private sealed class FixtureUnit : ICustomerOrderUnitReferenceValidator
    {
        public Task<bool> ValidateAsync(DbTransaction tx, CompanyId company, CustomerOrderLine line, CancellationToken ct) => throw new InvalidOperationException("No unit lookup should occur before connection.");
    }
    private sealed class BlockConnection : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("blocked before SQL");
    }
    [Fact]
    public async Task Party_validation_fails_before_connecting_without_a_sales_transaction()
    {
        var options = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer("Server=unused;Database=unused").Options;
        await using var context = new SalesOrderPersistenceContext(options);
        await Assert.ThrowsAsync<InvalidOperationException>(() => CoordinatedCustomerOrderCreator.PartyExistsWithinTransactionAsync(
            context, new CompanyId("company"), new CustomerRelationshipReference("relationship"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Product_lines_are_rejected_before_any_database_operation()
    {
        var options = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer("Server=unused;Database=unused").Options;
        using var context = new SalesOrderPersistenceContext(options);
        var coordinator = new CoordinatedCustomerOrderCreator(new SqlCustomerOrderCreator(context), context);
        Assert.False(coordinator.CheckpointGoodOnly);
        Assert.True(new CoordinatedCustomerOrderCreator(new SqlCustomerOrderCreator(context),context,checkpointGoodOnly:true).CheckpointGoodOnly);
        var line = new CustomerOrderLine(new("line"), new("product"), new Quantity(1, new UomId("unit")));
        await Assert.ThrowsAsync<NotSupportedException>(() => coordinator.CreateAsync(new("company"), new("order"), new("relationship"), [line], "key", _ => Task.FromResult(true), TestContext.Current.CancellationToken));
    }
    [Fact]
    public async Task InitialLinesWithUnitProviderReachTransactionalWriterWithoutConnecting()
    {
        var options = new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer("Server=unused;Database=unused").AddInterceptors(new BlockConnection()).Options;
        await using var context = new SalesOrderPersistenceContext(options);
        var coordinator = new CoordinatedCustomerOrderCreator(new SqlCustomerOrderCreator(context), context, new FixtureUnit(), contexts: new Access());
        var line = new CustomerOrderLine(new("line"), new("product"), new Quantity(1, new UomId("unit")));
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => coordinator.CreateAsync(new("company"), new("order"), new("relationship"), [line], "key", _ => Task.FromResult(true), TestContext.Current.CancellationToken));
        Assert.Equal("blocked before SQL", error.Message); Assert.Equal(System.Data.ConnectionState.Closed, context.Database.GetDbConnection().State);
    }
}
