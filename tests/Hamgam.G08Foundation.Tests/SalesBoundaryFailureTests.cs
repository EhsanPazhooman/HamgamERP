using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Xunit;

public class SalesBoundaryFailureTests
{
    private sealed class Access(int mode) : IEffectiveContextAccessor
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => mode switch
        {
            1 => throw new InvalidOperationException(),
            2 => throw new OperationCanceledException(ct),
            3 => ValueTask.FromResult<IEffectiveContext?>(null),
            _ => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("company")))
        };
    }
    private sealed record Context(Hamgam.Foundation.Contracts.ActorId Actor, Hamgam.Foundation.Contracts.CompanyId Company) : IEffectiveContext;
    private sealed class Auth(bool throws) : IDerivedOrderAuthorizer, ICommitSalesOrderAuthorizer, ISalesDraftAuthorizer
    {
        private ValueTask<bool> Result() => throws ? throw new InvalidOperationException() : ValueTask.FromResult(false);
        public ValueTask<bool> CanDeriveAsync(IEffectiveContext c, CancellationToken ct) => Result();
        public ValueTask<bool> CanCommitAsync(IEffectiveContext c, CancellationToken ct) => Result();
        public ValueTask<bool> CanMaintainAsync(IEffectiveContext c, CancellationToken ct) => Result();
        public ValueTask<bool> CanReadAsync(IEffectiveContext c, CancellationToken ct) => Result();
    }
    [Theory] [InlineData(1, false)] [InlineData(0, true)]
    public async Task Dependency_exceptions_before_transaction_are_typed(int mode, bool authThrows)
    {
        var access = new Access(mode); var auth = new Auth(authThrows); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(DerivedOrderCode.TechnicalFailure, (await new DeriveSalesOrder(access, auth, null, null, null).ExecuteAsync(new("co"), new("v"), "k", ct)).Code);
        Assert.Equal(CommitSalesOrderCode.TechnicalFailure, (await new CommitSalesOrder(access, auth, null, null, null, null, TimeProvider.System, null).ExecuteAsync(new("so"), new("v"), "k", ct)).Code);
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, (await new SalesDraftAccess(access, auth, null, null).SetPriceAsync(new("so"), new("v"), new("x"), null, ct)).Code);
    }
    [Fact] public async Task Missing_denied_and_cancellation_remain_distinct()
    {
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal(DerivedOrderCode.ContextUnavailable, (await new DeriveSalesOrder(new Access(3), new Auth(false), null, null, null).ExecuteAsync(new("co"), new("v"), "k", ct)).Code);
        Assert.Equal(DerivedOrderCode.Unauthorized, (await new DeriveSalesOrder(new Access(0), new Auth(false), null, null, null).ExecuteAsync(new("co"), new("v"), "k", ct)).Code);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await new DeriveSalesOrder(new Access(2), new Auth(false), null, null, null).ExecuteAsync(new("co"), new("v"), "k", ct));
    }
}
