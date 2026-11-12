using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public class SalesDraftAccessTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("c"))); }
    private sealed class Auth(bool allowed) : ISalesDraftAuthorizer
    {
        public ValueTask<bool> CanMaintainAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed);
        public ValueTask<bool> CanReadAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed);
    }
    private sealed class Store(CustomerOrder source, SalesOrderDraft order) : ISalesDraftMaintenanceTransaction, ISalesOrderReader, ISalesSourceReader
    {
        public SalesOrderDraft Order = order; public CustomerOrder Source = source; public bool NoOrder; public bool Clone; public bool Corrupt;
        public ValueTask<SalesOrderAccessResult> ExecuteAsync(CompanyId c, SalesOrderId id, SalesOrderVersion v, Func<SalesOrderDraft, SalesOrderAccessResult> change, CancellationToken ct)
        { if (v.OpaqueValue != "v") return ValueTask.FromResult(new SalesOrderAccessResult(SalesOrderAccessCode.StaleConflict)); var r = change(Order); if (r.Order is not null) { Order = r.Order; if (Clone || Corrupt) r = r with { Order = r.Order.SetPrice(new("x"), new(Corrupt ? 9 : 3, new("IRR"))) }; } return ValueTask.FromResult(r); }
        public ValueTask<SalesOrderDraft?> FindAsync(CompanyId c, SalesOrderId id, CancellationToken ct) => ValueTask.FromResult<SalesOrderDraft?>(Order);
        ValueTask<SalesSourceFacts> ISalesSourceReader.FindAsync(CompanyId c, CustomerOrderId id, CancellationToken ct) => ValueTask.FromResult(new SalesSourceFacts(Source, NoOrder ? null : Order));
    }
    private static (CustomerOrder, SalesOrderDraft) Make()
    {
        var source = new CustomerOrder(new("co"), new("c"), new("rel"), new("n")).AddLine(new(new("a"), new("p"), new(1, new("kg")))).Accept(new("actor"), DateTimeOffset.UnixEpoch);
        return (source, SalesOrderDraft.Derive(new("so"), new("c"), new("n"), source, new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("a")] = new("x") }));
    }
    [Fact] public async Task Maintenance_and_read_are_scoped_and_versioned()
    {
        var (source, draft) = Make(); var store = new Store(source, draft); var service = new SalesDraftAccess(new Access(), new Auth(true), store, store); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(SalesOrderAccessCode.StaleConflict, (await service.SetPriceAsync(new("so"), new("old"), new("x"), new(3, new("IRR")), ct)).Code);
        var updated = await service.SetPriceAsync(new("so"), new("v"), new("x"), new(3, new("IRR")), ct);
        Assert.Equal(SalesOrderAccessCode.Success, updated.Code); Assert.Equal(source.Lines[0].Id, updated.Order!.Lines[0].SourceLineId);
        Assert.Equal(3, (await service.ReadAsync(new("so"), ct)).Order!.Lines[0].Price!.Amount);
        Assert.Equal(SalesOrderAccessCode.NotFound, (await service.ReadAsync(new("other"), ct)).Code);
        Assert.Equal(SalesOrderAccessCode.Unauthorized, (await new SalesDraftAccess(new Access(), new Auth(false), store, store).ReadAsync(new("so"), ct)).Code);
    }
    [Fact] public async Task Progress_distinguishes_absent_draft_and_committed()
    {
        var (source, draft) = Make(); var store = new Store(source, draft); var service = new ReadSalesProgress(new Access(), new Auth(true), store); var ct = TestContext.Current.CancellationToken;
        store.NoOrder = true; Assert.Equal(SalesProgress.AcceptedWithoutSalesOrder, (await service.ExecuteAsync(source.Id, ct)).Progress);
        store.NoOrder = false; Assert.Equal(SalesProgress.Draft, (await service.ExecuteAsync(source.Id, ct)).Progress);
        var ready = draft.SetPrice(new("x"), new(4, new("IRR")));
        store.Order = ready.Commit(new("actor"), DateTimeOffset.UnixEpoch, new(new("c"), new("rel"), true, true, new[] { new CustomerOrderProductReference("p") }, new(CommittedPartyKind.Person, "person"), new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [new("p")] = CommittedProductKind.Good }));
        Assert.Equal(SalesProgress.Committed, (await service.ExecuteAsync(source.Id, ct)).Progress);
        Assert.Equal(SalesOrderAccessCode.NotFound, (await service.ExecuteAsync(new("other"), ct)).Code);
    }
    [Fact] public async Task Equivalent_maintenance_result_is_accepted_but_changed_result_is_unknown()
    {
        var (source, draft) = Make(); var store = new Store(source, draft) { Clone = true }; var ct = TestContext.Current.CancellationToken;
        var service = new SalesDraftAccess(new Access(), new Auth(true), store, store);
        Assert.Equal(SalesOrderAccessCode.Success, (await service.SetPriceAsync(new("so"), new("v"), new("x"), new(3, new("IRR")), ct)).Code);
        store.Corrupt = true;
        Assert.Equal(SalesOrderAccessCode.UnknownOutcome, (await service.SetPriceAsync(new("so"), new("v"), new("x"), new(3, new("IRR")), ct)).Code);
    }}
