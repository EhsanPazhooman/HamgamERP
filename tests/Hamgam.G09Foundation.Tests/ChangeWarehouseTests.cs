using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Xunit;

public class ChangeWarehouseTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("c"))); }
    private sealed class Auth(bool allow) : IWarehouseChangeAuthorizer { public ValueTask<bool> CanChangeWarehouseAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allow); }
    private sealed class Wh(bool foreign) : IWarehouseStore
    {
        public ValueTask<Warehouse?> FindAsync(CompanyId c, WarehouseId id, CancellationToken ct) => ValueTask.FromResult<Warehouse?>(new(id, foreign ? new("other") : c));
        public ValueTask<bool> TryCreateAsync(Warehouse w, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId c, WarehouseId? id, int n, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Reservations(IReadOnlyList<WarehouseId>? ids) : IFulfillmentReservationReader { public ValueTask<IReadOnlyList<WarehouseId>?> ActiveWarehouseIdsAsync(CompanyId c, FulfillmentId id, CancellationToken ct) => ValueTask.FromResult(ids); }
    private sealed class Tx(PlannedFulfillment order) : IWarehouseChangeTransaction
    {
        public PlannedFulfillment Current = order; public bool Planned = true;
        public async ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId c, ActorId a, FulfillmentId id, FulfillmentVersion v, Func<PlannedFulfillment, bool, CancellationToken, ValueTask<PlanFulfillmentResult>> change, CancellationToken ct)
        { if (v.OpaqueValue != "v1") return new(PlanFulfillmentCode.StaleConflict); var result = await change(Current, Planned, ct); if (result.Fulfillment is not null) { Current = result.Fulfillment; return result with { Version = new("v2") }; } return result; }
    }
    private static PlannedFulfillment Plan() => PlannedFulfillment.Create(new("f"), new("n"), new("c"), "so", "old", [new(new("line"), "source", new(1, new("kg")))], [new("so", "source", new("c"), true, true, new(10, new("kg")), new(0, new("kg")))]);
    private static ChangeFulfillmentWarehouse Service(Tx? tx, IReadOnlyList<WarehouseId>? active, bool allow = true, bool foreign = false) => new(new Access(), new Auth(allow), new Wh(foreign), new Reservations(active), tx, TimeProvider.System);
    [Fact] public async Task Change_records_immutable_history_and_revising_allocations_preserves_it()
    {
        var tx = new Tx(Plan()); var result = await Service(tx, []).ExecuteAsync(new("f"), new("v1"), new("new"), TestContext.Current.CancellationToken);
        Assert.Equal(PlanFulfillmentCode.Success, result.Code); Assert.Equal("v2", result.Version!.OpaqueValue);
        var fact = Assert.Single(result.Fulfillment!.WarehouseHistory); Assert.Equal("old", fact.Previous); Assert.Equal("new", fact.Current); Assert.Equal("actor", fact.Actor.Value);
        Assert.Empty(Plan().WarehouseHistory); Assert.Throws<NotSupportedException>(() => ((IList<WarehouseChange>)result.Fulfillment.WarehouseHistory).Clear());
        var edited = result.Fulfillment.ReviseAllocations(result.Fulfillment.Lines, [new("so", "source", new("c"), true, true, new(10, new("kg")), new(0, new("kg")))]);
        Assert.Equal(fact, Assert.Single(edited.WarehouseHistory));
    }
    [Fact] public async Task Denies_incompatible_reservation_departure_and_unavailable_authority()
    {
        var tx = new Tx(Plan()); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, (await Service(tx, [new("old")]).ExecuteAsync(new("f"), new("v1"), new("new"), ct)).Code);
        Assert.Equal(PlanFulfillmentCode.TechnicalFailure, (await Service(tx, null).ExecuteAsync(new("f"), new("v1"), new("new"), ct)).Code);
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, (await Service(tx, [], foreign: true).ExecuteAsync(new("f"), new("v1"), new("new"), ct)).Code);
        tx.Planned = false; Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, (await Service(tx, []).ExecuteAsync(new("f"), new("v1"), new("new"), ct)).Code);
        Assert.Equal(PlanFulfillmentCode.StaleConflict, (await Service(tx, []).ExecuteAsync(new("f"), new("old"), new("new"), ct)).Code);
        Assert.Equal(PlanFulfillmentCode.Unauthorized, (await Service(tx, [], allow: false).ExecuteAsync(new("f"), new("v1"), new("new"), ct)).Code);
        Assert.Equal("old", tx.Current.WarehouseId); Assert.Empty(tx.Current.WarehouseHistory);
    }
}
