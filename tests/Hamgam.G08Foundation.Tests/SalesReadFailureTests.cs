using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public class SalesReadFailureTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(int mode) : IEffectiveContextAccessor
    {
        public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => mode switch
        {
            1 => throw new InvalidOperationException("context detail"),
            2 => throw new OperationCanceledException(ct),
            3 => ValueTask.FromResult<IEffectiveContext?>(null),
            _ => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("company")))
        };
    }
    private sealed class Auth(int mode) : ISalesDraftAuthorizer
    {
        public ValueTask<bool> CanMaintainAsync(IEffectiveContext c, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<bool> CanReadAsync(IEffectiveContext c, CancellationToken ct) => mode switch
        {
            1 => throw new InvalidOperationException("authorization detail"),
            2 => throw new OperationCanceledException(ct),
            3 => ValueTask.FromResult(false),
            _ => ValueTask.FromResult(true)
        };
    }
    private sealed class Reader : ISalesOrderReader, ISalesSourceReader
    {
        public int OrderCalls, SourceCalls;
        public readonly SalesOrderDraft Order;
        public Reader()
        {
            var source = new CustomerOrder(new("co"), new("company"), new("rel"), new("number"))
                .AddLine(new(new("line"), new("product"), new(1, new("kg"))))
                .Accept(new("actor"), DateTimeOffset.UnixEpoch);
            Order = SalesOrderDraft.Derive(new("so"), new("company"), new("number"), source,
                new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("line")] = new("sales-line") });
        }
        public ValueTask<VersionedSalesOrder?> FindAsync(CompanyId company, SalesOrderId id, CancellationToken ct)
        { OrderCalls++; return ValueTask.FromResult<VersionedSalesOrder?>(null); }
        ValueTask<SalesSourceFacts> ISalesSourceReader.FindAsync(CompanyId company, CustomerOrderId id, CancellationToken ct)
        { SourceCalls++; return ValueTask.FromResult(new SalesSourceFacts(null, null)); }
    }
    private static async Task<(SalesOrderAccessCode order, SalesProgressResult progress)> Read(IEffectiveContextAccessor contexts, ISalesDraftAuthorizer auth, Reader? reader)
    {
        var ct = TestContext.Current.CancellationToken;
        var order = await new SalesDraftAccess(contexts, auth, null, reader).ReadAsync(new("so"), ct);
        var progress = await new ReadSalesProgress(contexts, auth, reader).ExecuteAsync(new("co"), ct);
        return (order.Code, progress);
    }
    [Theory]
    [InlineData(1, 0)] [InlineData(0, 1)]
    public async Task Read_dependency_exception_returns_typed_failure_without_reader_access(int accessMode, int authMode)
    {
        var reader = new Reader(); var result = await Read(new Access(accessMode), new Auth(authMode), reader);
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, result.order);
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, result.progress.Code);
        Assert.Null(result.progress.Source); Assert.Null(result.progress.Order); Assert.Null(result.progress.Progress);
        Assert.Equal(0, reader.OrderCalls); Assert.Equal(0, reader.SourceCalls);
        Assert.Null(reader.Order.Commitment); Assert.Null(Assert.Single(reader.Order.Lines).Price);
    }
    [Theory]
    [InlineData(2, 0)] [InlineData(0, 2)]
    public async Task Read_dependency_cancellation_propagates_without_reader_access(int accessMode, int authMode)
    {
        var reader = new Reader(); var access = new Access(accessMode); var auth = new Auth(authMode); var ct = TestContext.Current.CancellationToken;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await new SalesDraftAccess(access, auth, null, reader).ReadAsync(new("so"), ct));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await new ReadSalesProgress(access, auth, reader).ExecuteAsync(new("co"), ct));
        Assert.Equal(0, reader.OrderCalls); Assert.Equal(0, reader.SourceCalls); Assert.Null(reader.Order.Commitment);
    }
    [Fact] public async Task Missing_denied_unbound_and_authoritative_not_found_remain_distinct()
    {
        var denied = await Read(new Access(0), new Auth(3), new Reader());
        Assert.Equal(SalesOrderAccessCode.Unauthorized, denied.order); Assert.Equal(SalesOrderAccessCode.Unauthorized, denied.progress.Code);
        var missing = await Read(new Access(3), new Auth(0), new Reader());
        Assert.Equal(SalesOrderAccessCode.ContextUnavailable, missing.order); Assert.Equal(SalesOrderAccessCode.ContextUnavailable, missing.progress.Code);
        var unbound = await Read(new Access(0), new Auth(0), null);
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, unbound.order); Assert.Equal(SalesOrderAccessCode.TechnicalFailure, unbound.progress.Code); Assert.Null(unbound.progress.Progress);
        var reader = new Reader(); var absent = await Read(new Access(0), new Auth(0), reader);
        Assert.Equal(SalesOrderAccessCode.NotFound, absent.order); Assert.Equal(SalesOrderAccessCode.NotFound, absent.progress.Code);
        Assert.Null(absent.progress.Progress); Assert.Equal(1, reader.OrderCalls); Assert.Equal(1, reader.SourceCalls);
        Assert.Null(reader.Order.Commitment); Assert.Null(Assert.Single(reader.Order.Lines).Price);
    }
}
