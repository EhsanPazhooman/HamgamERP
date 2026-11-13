using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Xunit;

public class MaintainPlannedFulfillmentTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("c"))); }
    private sealed class Auth(bool allow) : IMaintainFulfillmentAuthorizer { public ValueTask<bool> CanMaintainAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allow); }
    private static PlanningCapacity Capacity(decimal open = 0) => new("so", "line", new("c"), true, true, new(100, new("kg")), new(open, new("kg")));
    private static FulfillmentAllocation Item(decimal quantity = 30) => new(new("ful-line"), "line", new(quantity, new("kg")));
    private static PlannedFulfillment Plan() => PlannedFulfillment.Create(new("ful"), new("number"), new("c"), "so", "wh", [Item()], [Capacity()]);
    // Controlled model; no durable version, isolation or authorization guarantee.
    private sealed class Tx : IMaintainFulfillmentTransaction
    {
        public PlannedFulfillment Current = Plan(); public bool Departed; public decimal Open; public bool Cancel; public bool Other;
        public async ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company, ActorId actor, FulfillmentId id, FulfillmentVersion version, Func<PlannedFulfillment, FulfillmentMaintenanceFacts, CancellationToken, ValueTask<PlanFulfillmentResult>> change, CancellationToken ct)
        {
            if (Cancel) throw new OperationCanceledException(ct);
            if (version.OpaqueValue != "v1") return new(PlanFulfillmentCode.StaleConflict);
            var facts = Other ? new[] { Capacity(Open), new PlanningCapacity("so", "line2", new("c"), true, true, new(50, new("kg")), new(0, new("kg"))) } : new[] { Capacity(Open) };
            var result = await change(Current, new(!Departed, facts), ct);
            if (result.Code == PlanFulfillmentCode.Success) { Current = result.Fulfillment!; return result with { Version = new("v2") }; }
            return result;
        }
    }
    [Fact] public async Task Revise_quantity_revalidates_capacity_and_returns_owner_version()
    {
        var tx = new Tx { Open = 20 }; var ct = TestContext.Current.CancellationToken;
        var service = new MaintainPlannedFulfillment(new Access(), new Auth(true), tx);
        var result = await service.ExecuteAsync(new("ful"), new("v1"), [Item(50)], ct);
        Assert.Equal(PlanFulfillmentCode.Success, result.Code); Assert.Equal("v2", result.Version!.OpaqueValue);
        Assert.Equal("line", Assert.Single(result.Fulfillment!.Lines).SalesOrderLineId); Assert.Equal(50, tx.Current.Lines[0].Quantity.Amount);
        Assert.Equal(PlanFulfillmentCode.StaleConflict, (await service.ExecuteAsync(new("ful"), new("stale"), [Item()], ct)).Code);
    }
    [Fact] public async Task Rejects_departure_excess_empty_remapping_and_missing_authority()
    {
        var tx = new Tx(); var ct = TestContext.Current.CancellationToken; var service = new MaintainPlannedFulfillment(new Access(), new Auth(true), tx);
        tx.Departed = true; Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, (await service.ExecuteAsync(new("ful"), new("v1"), [Item()], ct)).Code);
        tx.Departed = false; tx.Open = 80; Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, (await service.ExecuteAsync(new("ful"), new("v1"), [Item()], ct)).Code);
        tx.Open = 0; Assert.Equal(PlanFulfillmentCode.InvalidInput, (await service.ExecuteAsync(new("ful"), new("v1"), [], ct)).Code);
        Assert.Equal(PlanFulfillmentCode.InvalidInput, (await service.ExecuteAsync(new("ful"), new("v1"), [Item() with { SalesOrderLineId = "other" }], ct)).Code);
        Assert.Equal(30, tx.Current.Lines[0].Quantity.Amount);
        Assert.Equal(PlanFulfillmentCode.TechnicalFailure, (await new MaintainPlannedFulfillment(new Access(), new Auth(true), null).ExecuteAsync(new("ful"), new("v1"), [Item()], ct)).Code);
        Assert.Equal(PlanFulfillmentCode.Unauthorized, (await new MaintainPlannedFulfillment(new Access(), new Auth(false), tx).ExecuteAsync(new("ful"), new("v1"), [Item()], ct)).Code);
    }
    [Fact] public async Task Wrong_target_and_cancellation_do_not_mutate()
    {
        var tx = new Tx(); var ct = TestContext.Current.CancellationToken; var service = new MaintainPlannedFulfillment(new Access(), new Auth(true), tx);
        Assert.Equal(PlanFulfillmentCode.NotFound, (await service.ExecuteAsync(new("other"), new("v1"), [Item(40)], ct)).Code);
        tx.Cancel = true;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await service.ExecuteAsync(new("ful"), new("v1"), [Item(40)], ct));
        Assert.Equal(30, tx.Current.Lines[0].Quantity.Amount);
    }    [Fact] public async Task Add_and_remove_lines_preserve_source_and_reject_foreign_company()
    {
        var tx = new Tx { Other = true }; var ct = TestContext.Current.CancellationToken; var service = new MaintainPlannedFulfillment(new Access(), new Auth(true), tx);
        var second = new FulfillmentAllocation(new("ful-line2"), "line2", new(20, new("kg")));
        var added = await service.ExecuteAsync(new("ful"), new("v1"), [Item(), second], ct);
        Assert.Equal(PlanFulfillmentCode.Success, added.Code); Assert.Equal(2, added.Fulfillment!.Lines.Count);
        var removed = await service.ExecuteAsync(new("ful"), new("v1"), [second], ct);
        Assert.Equal(PlanFulfillmentCode.Success, removed.Code); Assert.Equal("line2", Assert.Single(removed.Fulfillment!.Lines).SalesOrderLineId);
        var foreignPlan = PlannedFulfillment.Create(new("ful"), new("n"), new("foreign"), "so", "wh", [Item()], [Capacity() with { Company = new("foreign") }]);
        tx.Current = foreignPlan;
        Assert.Equal(PlanFulfillmentCode.NotFound, (await service.ExecuteAsync(new("ful"), new("v1"), [Item()], ct)).Code);
    }}
