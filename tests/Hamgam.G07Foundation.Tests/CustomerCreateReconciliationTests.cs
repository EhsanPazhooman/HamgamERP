using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

public sealed class CustomerCreateReconciliationTests
{
    private sealed record Context(ActorId Actor,CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct)=>ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"),new("company"))); }
    private sealed class Deny : ICustomerCreateReconciliationAuthorizer { public ValueTask<bool> CanReconcileAsync(IEffectiveContext context,CancellationToken ct)=>ValueTask.FromResult(false); }
    [Fact]
    public async Task MissingOrDeniedIndependentPermissionFailsClosedBeforeDatabaseAccess()
    {
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer("Server=unused;Database=unused").Options;
        await using var db=new SalesOrderPersistenceContext(options);var writer=new SqlCustomerOrderCreator(db);
        Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,await new CustomerCreateReconciliation(new Access(),null,writer).FencePreparedAsync("key",Guid.NewGuid(),TestContext.Current.CancellationToken));
        Assert.Equal(AtomicOrderCreateStatus.RecoveryUnavailable,await new CustomerCreateReconciliation(new Access(),new Deny(),writer).FencePreparedAsync("key",Guid.NewGuid(),TestContext.Current.CancellationToken));
        Assert.Equal(System.Data.ConnectionState.Closed,db.Database.GetDbConnection().State);
    }
}
