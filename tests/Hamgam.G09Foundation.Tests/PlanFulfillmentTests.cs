using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Sales.Domain;
using Xunit;

public class PlanFulfillmentTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("company"))); }
    private sealed class Auth(bool allowed) : IPlanFulfillmentAuthorizer { public ValueTask<bool> CanPlanAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Warehouses(bool foreign) : IWarehouseStore
    {
        public ValueTask<Warehouse?> FindAsync(CompanyId c, WarehouseId id, CancellationToken ct) => ValueTask.FromResult<Warehouse?>(new(id, foreign ? new("foreign") : c));
        public ValueTask<bool> TryCreateAsync(Warehouse w, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId c, WarehouseId? after, int limit, CancellationToken ct) => throw new NotSupportedException();
    }
    // Controlled inputs and outcome, not durable concurrency evidence.
    private sealed class Transaction(SalesOrderDraft order, decimal open = 0) : IPlanFulfillmentTransaction
    {
        public async ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company, ActorId actor, SalesOrderId source, SalesOrderVersion version, Func<SalesOrderDraft, PlanAllocation, CancellationToken, ValueTask<PlanFulfillmentResult>> decide, CancellationToken ct)
        {
            if (version.OpaqueValue != "source-v1") return new(PlanFulfillmentCode.StaleConflict);
            var capacity = new PlanningCapacity("so", "so-line", company, true, true, new(100, new("kg")), new(open, new("kg")));
            var result = await decide(order, new(new("f"), new("number"), [capacity]), ct);
            return result.Code == PlanFulfillmentCode.Success ? result with { Version = new("f-v1") } : result;
        }
    }
    private static SalesOrderDraft Source(bool committed = true, CommittedProductKind kind = CommittedProductKind.Good)
    {
        var co = new CustomerOrder(new("co"), new("company"), new("rel"), new("co-number"))
            .AddLine(new(new("co-line"), new("product"), new(100, new("kg")))).Accept(new("actor"), DateTimeOffset.UnixEpoch);
        var order = SalesOrderDraft.Derive(new("so"), new("company"), new("so-number"), co, new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("co-line")] = new("so-line") }).SetPrice(new("so-line"), new(10, new("IRR")));
        return committed ? order.Commit(new("actor"), DateTimeOffset.UnixEpoch, new(new("company"), new("rel"), true, true, new[] { new CustomerOrderProductReference("product") }, new(CommittedPartyKind.Person, "person"), new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [new("product")] = kind })) : order;
    }
    private static FulfillmentAllocation[] Lines() => [new(new("f-line"), "so-line", new(30, new("kg")))];
    [Fact] public async Task Plans_partial_committed_good_without_stock_input()
    {
        var service = new PlanFulfillment(new Access(), new Auth(true), new Warehouses(false), new Transaction(Source()));
        var result = await service.ExecuteAsync(new("so"), new("source-v1"), new("wh"), Lines(), TestContext.Current.CancellationToken);
        Assert.Equal(PlanFulfillmentCode.Success, result.Code); Assert.Equal("f-v1", result.Version!.OpaqueValue);
        Assert.Equal("so-line", Assert.Single(result.Fulfillment!.Lines).SalesOrderLineId); Assert.Equal(30, result.Fulfillment.Lines[0].Quantity.Amount);
    }
    [Fact] public async Task Rejects_capacity_ineligible_sources_and_missing_or_foreign_dependencies()
    {
        var ct = TestContext.Current.CancellationToken;
        async Task<PlanFulfillmentCode> Run(SalesOrderDraft s, decimal open = 0, bool foreign = false, string version = "source-v1") => (await new PlanFulfillment(new Access(), new Auth(true), new Warehouses(foreign), new Transaction(s, open)).ExecuteAsync(new("so"), new(version), new("wh"), Lines(), ct)).Code;
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, await Run(Source(), open: 80));
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, await Run(Source(false)));
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, await Run(Source(kind: CommittedProductKind.Service)));
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, await Run(Source(), foreign: true));
        Assert.Equal(PlanFulfillmentCode.StaleConflict, await Run(Source(), version: "old"));
        Assert.Equal(PlanFulfillmentCode.Unauthorized, (await new PlanFulfillment(new Access(), new Auth(false), new Warehouses(false), new Transaction(Source())).ExecuteAsync(new("so"), new("source-v1"), new("wh"), Lines(), ct)).Code);
        Assert.Equal(PlanFulfillmentCode.TechnicalFailure, (await new PlanFulfillment(new Access(), new Auth(true), null, null).ExecuteAsync(new("so"), new("source-v1"), new("wh"), Lines(), ct)).Code);
    }
}
