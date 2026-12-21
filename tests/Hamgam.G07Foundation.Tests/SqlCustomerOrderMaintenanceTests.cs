using Hamgam.Foundation.Contracts;
using Hamgam.Application.Sales;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using Xunit;

public sealed class SqlCustomerOrderMaintenanceTests
{
    [Fact] public void Acceptance_request_encoding_preserves_field_boundaries_and_exact_code_units()
    {
        Assert.Equal(SqlCustomerOrderMaintenance.Encode("order","version"),SqlCustomerOrderMaintenance.Encode("order","version"));
        Assert.NotEqual(SqlCustomerOrderMaintenance.Encode("ab","c"),SqlCustomerOrderMaintenance.Encode("a","bc"));
        Assert.NotEqual(SqlCustomerOrderMaintenance.Encode("order","A"),SqlCustomerOrderMaintenance.Encode("order","a"));
    }
    private sealed record Context(ActorId Actor,CompanyId Company) : IEffectiveContext;
    private sealed class ForeignContext : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct)=>ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"),new("other"))); }
    private sealed class UnusedAcceptance : ICustomerOrderAcceptanceCoordinator
    {
        public Task<CustomerOrderActionResult?> BeginAsync(DbTransaction tx,CompanyId c,ActorId a,CustomerOrderId id,CustomerOrderVersion v,string key,CancellationToken ct)=>throw new InvalidOperationException("must not run");
        public Task<bool> ValidateAsync(DbTransaction tx,CompanyId c,CustomerOrder order,CancellationToken ct)=>throw new InvalidOperationException("must not run");
        public Task CompleteAsync(DbTransaction tx,CompanyId c,ActorId a,CustomerOrderId id,CustomerOrderVersion v,string key,CustomerOrder order,CustomerOrderVersion result,CancellationToken ct)=>throw new InvalidOperationException("must not run");
    }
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
    [Fact] public async Task Acceptance_fails_before_any_decision_when_transaction_cannot_start()
    {
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer("Server=unused;Database=unused").AddInterceptors(new RefuseConnection()).Options;
        await using var db=new SalesOrderPersistenceContext(options); var called=false;
        var result=await new SqlCustomerOrderMaintenance(db).AcceptAsync(new("company"),new("actor"),new("order"),new("version"),"key",
            (tx,ct)=>{ called=true; return Task.FromResult(true); },
            (order,ct)=>{ called=true; return Task.FromResult<Hamgam.Sales.Domain.CustomerOrder?>(order); },
            (tx,order,ct)=>{ called=true; return Task.FromResult(true); },
            (tx,order,version,ct)=>{ called=true; return Task.CompletedTask; },TestContext.Current.CancellationToken);
        Assert.Equal(SqlMaintenanceStatus.TechnicalFailure,result.Status); Assert.False(called);
    }
    [Fact] public async Task Acceptance_binding_rejects_foreign_context_before_database_access()
    {
        await using var db=new SalesOrderPersistenceDesignTimeFactory().CreateDbContext([]);
        var binding=new SqlCustomerOrderAcceptanceAdapter(new SqlCustomerOrderMaintenance(db),new ForeignContext(),new UnusedAcceptance(),new SqlCustomerOrderMaintenanceReferenceValidator(null));
        var result=await binding.ExecuteAsync(new("company"),new("order"),new("version"),"key",(order,ct)=>throw new InvalidOperationException("must not run"),TestContext.Current.CancellationToken);
        Assert.Equal(CustomerOrderActionCode.ContextUnavailable,result.Code);
        Assert.Equal(System.Data.ConnectionState.Closed,db.Database.GetDbConnection().State);
    }
}
