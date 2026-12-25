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
    private sealed class Store(CustomerOrder source, SalesOrderDraft order) : ISalesDraftMaintenanceTransaction, ISalesOrderReader, ISalesSourceReader, ISalesOrderNumberReader
    {
        public SalesOrderDraft Order = order; public CustomerOrder Source = source; public bool NoOrder; public bool Clone; public bool Corrupt; public string Version = "v"; public bool AdvanceVersion;
        public ValueTask<SalesOrderAccessResult> ExecuteAsync(CompanyId c, SalesOrderId id, SalesOrderVersion v, Func<SalesOrderDraft, SalesOrderAccessResult> change, CancellationToken ct)
        { if (v.OpaqueValue != Version) return ValueTask.FromResult(new SalesOrderAccessResult(SalesOrderAccessCode.StaleConflict)); var r = change(Order); if (r.Order is not null) { Order = r.Order; if (AdvanceVersion) Version = Version == "v1" ? "v2" : "v3"; if (Clone || Corrupt) r = r with { Order = r.Order.SetPrice(new("x"), new(Corrupt ? 9 : 3, new("IRR"))) }; } return ValueTask.FromResult(r.Order is null ? r : r with { Version = new(Version) }); }
        public ValueTask<VersionedSalesOrder?> FindAsync(CompanyId c, SalesOrderId id, CancellationToken ct) => ValueTask.FromResult<VersionedSalesOrder?>(new(Order, new(Version)));
        public ValueTask<VersionedSalesOrder?> FindByNumberAsync(CompanyId c, SalesOrderBusinessNumber number, CancellationToken ct) => ValueTask.FromResult<VersionedSalesOrder?>(c == Order.Company && number == Order.BusinessNumber ? new(Order, new(Version)) : null);
        ValueTask<SalesSourceFacts> ISalesSourceReader.FindAsync(CompanyId c, CustomerOrderId id, CancellationToken ct) => ValueTask.FromResult(new SalesSourceFacts(Source, NoOrder ? null : Order));
    }
    private static (CustomerOrder, SalesOrderDraft) Make()
    {
        var source = new CustomerOrder(new("co"), new("c"), new("rel"), new("n")).AddLine(new(new("a"), new("p"), new(1, new("kg")))).Accept(new("actor"), DateTimeOffset.UnixEpoch);
        return (source, SalesOrderDraft.Derive(new("so"), new("c"), new("n"), source, new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("a")] = new("x") }));
    }
    [Fact] public async Task Direct_maintenance_uses_owner_version_and_rejects_derived_scope_edits()
    {
        var (source, derived)=Make();
        var direct=SalesOrderDraft.CreateDirect(new("so"),new("c"),new("number"),new("rel")).PutDirectLine(new("x"),new("p"),new(2,new("kg")),new(3,new("IRR")));
        var store=new Store(source,direct) { Version="v1", AdvanceVersion=true };
        var service=new SalesDraftAccess(new Access(),new Auth(true),store,store);
        var ct=TestContext.Current.CancellationToken;
        var added=await service.PutDirectLineAsync(direct.Id,new("v1"),new("x"),new("p"),new(2,new("kg")),null,ct);
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition,added.Code); Assert.Null(Assert.Single(store.Order.Lines).SourceLineId);
        Assert.Equal(SalesOrderAccessCode.StaleConflict,(await service.RemoveDirectLineAsync(direct.Id,new("old"),new("x"),ct)).Code);
        var changed=await service.ChangeRelationshipAsync(direct.Id,new("v1"),new("other"),ct);
        Assert.Equal("other",changed.Order!.Relationship.Value);
        Assert.Empty((await service.RemoveDirectLineAsync(direct.Id,changed.Version,new("x"),ct)).Order!.Lines);
        store.Order=derived;
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition,(await service.ChangeRelationshipAsync(derived.Id,new(store.Version),new("other"),ct)).Code);
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition,(await service.RemoveDirectLineAsync(derived.Id,new(store.Version),new("x"),ct)).Code);
    }
    [Fact] public async Task Maintenance_and_read_are_scoped_and_versioned()
    {
        var (source, draft) = Make(); var store = new Store(source, draft); var service = new SalesDraftAccess(new Access(), new Auth(true), store, store); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, (await service.SetPriceAsync(new("so"), new("old"), new("x"), new(3, new("IRR")), ct)).Code);
        var updated = await service.SetPriceAsync(new("so"), new("v"), new("x"), new(3, new("IRR")), ct);
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, updated.Code); Assert.Equal(source.Lines[0].Id, store.Order.Lines[0].SourceLineId);
        Assert.Null((await service.ReadAsync(new("so"), ct)).Order!.Lines[0].Price);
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
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, (await service.SetPriceAsync(new("so"), new("v"), new("x"), new(3, new("IRR")), ct)).Code);
        store.Corrupt = true;
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, (await service.SetPriceAsync(new("so"), new("v"), new("x"), new(3, new("IRR")), ct)).Code);
    }    [Fact] public async Task Reverse_trace_requires_consistent_authoritative_ownership()
    {
        var (source, draft) = Make(); var store = new Store(source, draft); var ct = TestContext.Current.CancellationToken;
        var progress = new ReadSalesProgress(new Access(), new Auth(true), store, store);
        var result = await progress.BySalesOrderAsync(new("so"), ct);
        Assert.Equal(SalesOrderAccessCode.Success, result.Code); Assert.Equal(source.Id, result.Source!.Id);
        Assert.Equal(source.Lines[0].Id, Assert.Single(result.Order!.Lines).SourceLineId);
        store.NoOrder = true;
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, (await progress.BySalesOrderAsync(new("so"), ct)).Code);
        Assert.Equal(SalesOrderAccessCode.NotFound, (await progress.BySalesOrderAsync(new("other"), ct)).Code);
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, (await new ReadSalesProgress(new Access(), new Auth(true), null, store).BySalesOrderAsync(new("so"), ct)).Code);
        Assert.Equal(SalesOrderAccessCode.Unauthorized, (await new ReadSalesProgress(new Access(), new Auth(false), store, store).BySalesOrderAsync(new("so"), ct)).Code);
    }
    [Fact] public async Task Manual_pricing_is_retired_and_commitment_cannot_be_edited()
    {
        var (source, draft) = Make(); var store = new Store(source, draft); var ct = TestContext.Current.CancellationToken;
        var service = new SalesDraftAccess(new Access(), new Auth(true), store, store);
        var empty = await service.SetPriceAsync(new("so"), new("v"), new("x"), null, ct);
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, empty.Code); Assert.Null(store.Order.Commitment); Assert.Null(store.Order.Lines[0].Price);
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, (await new SalesDraftAccess(new Access(), new Auth(true), null, store).SetPriceAsync(new("so"), new("v"), new("x"), null, ct)).Code);
        store.Order = draft.SetPrice(new("x"), new(4, new("IRR"))).Commit(new("actor"), DateTimeOffset.UnixEpoch, new(new("c"), new("rel"), true, true, new[] { new CustomerOrderProductReference("p") }, new(CommittedPartyKind.Person, "person"), new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [new("p")] = CommittedProductKind.Good }));
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, (await service.SetPriceAsync(new("so"), new("v"), new("x"), null, ct)).Code);
        var read = await service.ReadAsync(new("so"), ct); Assert.Equal("person", read.Order!.Commitment!.Party!.Id); Assert.Equal("v", read.Version!.OpaqueValue);
    }    [Fact] public async Task Repeated_products_remain_separate_in_both_trace_directions()
    {
        var source = new CustomerOrder(new("co"), new("c"), new("rel"), new("n"))
            .AddLine(new(new("a"), new("p"), new(1, new("kg"))))
            .AddLine(new(new("b"), new("p"), new(2, new("kg")))).Accept(new("actor"), DateTimeOffset.UnixEpoch);
        var draft = SalesOrderDraft.Derive(new("so"), new("c"), new("n"), source, new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("a")] = new("x"), [new("b")] = new("y") });
        var store = new Store(source, draft); var trace = new ReadSalesProgress(new Access(), new Auth(true), store, store); var ct = TestContext.Current.CancellationToken;
        var fromSource = await trace.ExecuteAsync(source.Id, ct); var fromOrder = await trace.BySalesOrderAsync(draft.Id, ct);
        Assert.Equal(SalesOrderAccessCode.Success, fromSource.Code); Assert.Equal(SalesOrderAccessCode.Success, fromOrder.Code);
        Assert.Equal(new[] { "a", "b" }, fromOrder.Order!.Lines.Select(x => x.SourceLineId!.Value));
        Assert.Equal(CustomerOrderState.Accepted, fromSource.Source!.State);
        store.Source = new CustomerOrder(new("co"), new("foreign"), new("rel"), new("n")).AddLine(new(new("a"), new("p"), new(1, new("kg")))).Accept(new("actor"), DateTimeOffset.UnixEpoch);
        Assert.Equal(SalesOrderAccessCode.NotFound, (await trace.ExecuteAsync(source.Id, ct)).Code);
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, (await trace.BySalesOrderAsync(draft.Id, ct)).Code);
    }    [Fact] public async Task Authoritative_version_flows_through_read_and_maintenance()
    {
        var (source, draft) = Make(); var store = new Store(source, draft) { Version = "v1", AdvanceVersion = true }; var ct = TestContext.Current.CancellationToken;
        var service = new SalesDraftAccess(new Access(), new Auth(true), store, store);
        var read = await service.ReadAsync(draft.Id, ct); Assert.Equal("v1", read.Version!.OpaqueValue);
        var edit = await service.SetPriceAsync(draft.Id, read.Version, new("x"), new(5, new("IRR")), ct);
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, edit.Code); Assert.Equal("v1", store.Version);
        var stale = await service.SetPriceAsync(draft.Id, read.Version, new("x"), null, ct);
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, stale.Code); Assert.Null(stale.Version);
        var next = await service.SetPriceAsync(draft.Id, edit.Version, new("x"), new(7, new("IRR")), ct);
        Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, next.Code); Assert.Equal("v1", store.Version);
    }    [Fact] public async Task Typed_business_number_read_uses_owner_binding_and_preserves_version()
    {
        var (source, draft) = Make(); var store = new Store(source, draft); var ct = TestContext.Current.CancellationToken;
        var service = new SalesDraftAccess(new Access(), new Auth(true), store, store, store);
        var found = await service.ReadByNumberAsync(draft.BusinessNumber, ct);
        Assert.Equal(SalesOrderAccessCode.Success, found.Code); Assert.Equal(draft.Id, found.Order!.Id); Assert.Equal("v", found.Version!.OpaqueValue);
        Assert.Equal(SalesOrderAccessCode.NotFound, (await service.ReadByNumberAsync(new("other"), ct)).Code);
        Assert.Equal(SalesOrderAccessCode.TechnicalFailure, (await new SalesDraftAccess(new Access(), new Auth(true), store, store).ReadByNumberAsync(draft.BusinessNumber, ct)).Code);
    }    [Fact] public async Task Missing_owner_version_cannot_be_returned_as_success()
    {
        var (source, draft) = Make(); var store = new Store(source, draft) { Version = "" }; var ct = TestContext.Current.CancellationToken;
        var service = new SalesDraftAccess(new Access(), new Auth(true), store, store);
        var read = await service.ReadAsync(draft.Id, ct); Assert.Equal(SalesOrderAccessCode.TechnicalFailure, read.Code); Assert.Null(read.Version);
        var edit = await service.SetPriceAsync(draft.Id, new(""), new("x"), null, ct); Assert.Equal(SalesOrderAccessCode.BusinessPrecondition, edit.Code);
    }}
