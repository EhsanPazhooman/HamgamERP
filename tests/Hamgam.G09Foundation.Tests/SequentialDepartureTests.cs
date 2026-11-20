using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Contracts;
using Hamgam.Application.Sales;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Xunit;

public class SequentialDepartureTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("a"), new("c"))); }
    private sealed class Auth : IDepartureAuthorizer { public ValueTask<bool> CanDepartAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class PlanAuth : IPlanFulfillmentAuthorizer { public ValueTask<bool> CanPlanAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class SalesAuth : IDerivedOrderAuthorizer, ICommitSalesOrderAuthorizer, ISalesCommitPrerequisites
    {
        public ValueTask<bool> CanDeriveAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(true);
        public ValueTask<bool> CanCommitAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(true);
        public ValueTask<bool> IsSatisfiedAsync(IEffectiveContext c, SalesOrderDraft d, CancellationToken ct) => ValueTask.FromResult(true);
    }
    private sealed class Parties : ICustomerRelationshipStore
    {
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) => ValueTask.FromResult<CustomerRelationship?>(new(id, new PartyReference.Person(new("person")), c));
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c, PartyReference p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c, CustomerRelationshipState? s, int l, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship r, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Products : IProductStore
    {
        public ValueTask<Product?> FindAsync(CompanyId c, ProductId id, CancellationToken ct) => ValueTask.FromResult<Product?>(new(id, c, ProductKind.Good));
        public ValueTask<bool> TryCreateAsync(Product p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<Product>> ListAsync(CompanyId c, ProductId? id, int n, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Warehouses : IWarehouseStore
    {
        public ValueTask<Warehouse?> FindAsync(CompanyId c, WarehouseId id, CancellationToken ct) => ValueTask.FromResult<Warehouse?>(new(id, c));
        public ValueTask<bool> TryCreateAsync(Warehouse w, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId c, WarehouseId? id, int limit, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Destination : IFulfillmentDestinationAuthority { public ValueTask<bool?> HasCompleteSnapshotAsync(CompanyId c, FulfillmentId f, CancellationToken ct) => ValueTask.FromResult<bool?>(true); }
    private static Quantity Q(decimal n) => new(n, new("kg"));
    private sealed class DeliveryAuth : IDeliveryAuthorizer { public ValueTask<bool> CanDeliverAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class ReadAuth : IDeliveryHistoryAuthorizer { public ValueTask<bool> CanReadAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class ProgressAuth : IFulfillmentProgressAuthorizer { public ValueTask<bool> CanReadAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class Historical : IHistoricalDestinationAuthority { public ValueTask<HistoricalDestinationSnapshot?> ReadVerifiedAsync(CompanyId c, FulfillmentId f, CancellationToken ct) => ValueTask.FromResult<HistoricalDestinationSnapshot?>(new([1])); }
    private sealed class Tx : IStockDepartureTransaction, IDeliveryTransaction, IPlanFulfillmentTransaction, IDeliveryHistoryReader, IFulfillmentProgressReader, IDerivedOrderTransaction, ICommitSalesOrderTransaction, ICustomerOrderReader
    {
        public decimal Departed, OnHand = 12; public int Version = 1, Writes;
        public CustomerOrder? CustomerSource;
        public PlannedFulfillment? Plan; public SalesOrderDraft? Source;
        public ValueTask<CustomerOrder?> FindByIdAsync(CompanyId c, CustomerOrderId id, CancellationToken ct) => ValueTask.FromResult(CustomerSource?.Company == c && CustomerSource.Id == id ? CustomerSource : null);
        public ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId c, CustomerOrderBusinessNumber number, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId c, CustomerOrderId? id, int limit, CancellationToken ct) => throw new NotSupportedException();
        public async ValueTask<DerivedOrderResult> ExecuteAsync(CompanyId c, ActorId a, CustomerOrderId id, CustomerOrderVersion v, string key, Func<CustomerOrder, DerivedOrderAllocation, CancellationToken, ValueTask<DerivedOrderResult>> decide, CancellationToken ct)
        {
            if (CustomerSource is null || v.OpaqueValue != "customer-v1") return new(DerivedOrderCode.StaleConflict);
            var result = await decide(CustomerSource, new(new("so"), new("so-number"), new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("co-line")] = new("sales-line") }), ct);
            if (result.Code == DerivedOrderCode.Success) { Source = result.Order; return result with { Version = new("draft-v1") }; } return result;
        }
        public async ValueTask<CommitSalesOrderResult> ExecuteAsync(CompanyId c, ActorId a, SalesOrderId id, SalesOrderVersion v, string key, Func<SalesOrderDraft, CancellationToken, ValueTask<CommitSalesOrderResult>> decide, CancellationToken ct)
        {
            if (Source is null || v.OpaqueValue != "draft-v1") return new(CommitSalesOrderCode.StaleConflict);
            var result = await decide(Source, ct); if (result.Code == CommitSalesOrderCode.Success) { Source = result.Order; return result with { Version = new("sales-v1") }; } return result;
        }
        public async ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId c, ActorId a, SalesOrderId source, SalesOrderVersion v, Func<SalesOrderDraft, PlanAllocation, CancellationToken, ValueTask<PlanFulfillmentResult>> decide, CancellationToken ct)
        {
            if (Source is null || v.OpaqueValue != "sales-v1") return new(PlanFulfillmentCode.StaleConflict);
            var capacity = new PlanningCapacity(source.Value, "sales-line", c, true, true, Q(10), Q(Plan is null ? 0 : 10));
            var result = await decide(Source, new(new("f"), new("number"), [capacity]), ct);
            if (result.Code == PlanFulfillmentCode.Success) { Plan = result.Fulfillment; return result with { Version = new("v1") }; }
            return result;
        }
        private readonly Dictionary<string, (string Version, decimal Amount, DateTimeOffset When, DepartureResult Result)> outcomes = new();
        public int Deliveries; private DeliveryResult? delivered; private string? deliveryRequest;
        public ValueTask<FulfillmentProgressFacts?> ReadAsync(CompanyId c, string order, string line, CancellationToken ct)
        {
            if (Plan is null || Plan.Company != c || Plan.SalesOrderId != order || Plan.Lines[0].SalesOrderLineId != line) return ValueTask.FromResult<FulfillmentProgressFacts?>(null);
            var state = Deliveries != 0 ? FulfillmentProgressState.Completed : Departed > 0 ? FulfillmentProgressState.InProgress : FulfillmentProgressState.Planned;
            return ValueTask.FromResult<FulfillmentProgressFacts?>(new(Plan.Company, order, line, Q(10), Q(Deliveries == 0 ? 0 : 10), Q(0), [new(Plan.Id, Plan.Lines[0].Id, state, Plan.Lines[0].Quantity, Q(Departed))]));
        }
        private DeliveryHistoryFacts? HistoricalResult => delivered?.Delivery is not null && delivered.Document is not null ? new(delivered.Delivery, delivered.Document) : null;
        public ValueTask<DeliveryHistoryFacts?> ByFulfillmentAsync(CompanyId c, FulfillmentId f, CancellationToken ct) => ValueTask.FromResult(HistoricalResult?.Delivery.Fulfillment == f ? HistoricalResult : null);
        public ValueTask<DeliveryHistoryFacts?> ByDeliveryAsync(CompanyId c, DeliveryId d, CancellationToken ct) => ValueTask.FromResult(HistoricalResult?.Delivery.Id == d ? HistoricalResult : null);
        public ValueTask<DeliveryHistoryFacts?> ByDocumentAsync(CompanyId c, DeliveryDocumentId d, CancellationToken ct) => ValueTask.FromResult(HistoricalResult?.Document.Id == d ? HistoricalResult : null);
        public ValueTask<DeliveryHistoryFacts?> ByNumberAsync(CompanyId c, DeliveryDocumentNumber n, CancellationToken ct) => ValueTask.FromResult(HistoricalResult?.Document.Number == n ? HistoricalResult : null);
        public async ValueTask<DeliveryResult> ExecuteAsync(CompanyId c, ActorId a, FulfillmentId f, FulfillmentVersion v, string key, string receiver, DateTimeOffset occurrence, Func<DeliveryOwnerFacts, CancellationToken, ValueTask<DeliveryResult>> decide, CancellationToken ct)
        {
            var request = $"{v.OpaqueValue}|{key}|{receiver}|{occurrence:O}";
            if (delivered is not null && deliveryRequest == request) return delivered with { Replayed = true };
            if (v.OpaqueValue != $"v{Version}") return new(DeliveryCode.StaleConflict);
            var facts = new DeliveryOwnerFacts(Plan?.Company ?? c, Plan?.Id ?? f, Departed > 0, Deliveries != 0, [new(Plan?.Lines[0].Id ?? new("l"), Plan?.Lines[0].SalesOrderLineId ?? "sales-line", Plan?.Lines[0].Quantity ?? Q(10), Q(Departed))], new("delivery"), new("document"), new("number"));
            var result = await decide(facts, ct); if (result.Code != DeliveryCode.Success) return result;
            Deliveries++; Version++; deliveryRequest = request; delivered = result with { Version = new($"v{Version}") }; return delivered;
        }
        public async ValueTask<DepartureResult> ExecuteAsync(CompanyId c, ActorId a, FulfillmentId f, FulfillmentLineId l, FulfillmentVersion v, string key, string wh, Quantity q, DateTimeOffset when, IReadOnlyList<ReservationConsumption> mapping, Func<DepartureOwnerFacts, CancellationToken, ValueTask<DepartureResult>> decide, CancellationToken ct)
        {
            if (outcomes.TryGetValue(key, out var old)) return old.Version == v.OpaqueValue && old.Amount == q.Amount && old.When == when ? old.Result with { Replayed = true } : new(DepartureCode.IdempotencyConflict);
            if (v.OpaqueValue != $"v{Version}") return new(DepartureCode.StaleConflict);
            var facts = new DepartureOwnerFacts(Plan?.Company ?? c, Plan?.Id ?? f, Plan?.Lines[0].Id ?? l, Source?.Commitment?.Lines[0].Product.Value ?? "good", Plan?.WarehouseId ?? wh, true, Plan?.Lines[0].Quantity ?? Q(10), Q(Departed), Q(OnHand), ReservationPolicy.Optional, [], new($"d{Version}"), DestinationReady: true);
            var r = await decide(facts, ct); if (r.Code != DepartureCode.Success) return r;
            Departed += q.Amount; OnHand -= q.Amount; Writes++; Version++;
            var recorded = r with { Version = new($"v{Version}") }; outcomes.Add(key, (v.OpaqueValue, q.Amount, when, recorded)); return recorded;
        }
    }
    [Fact] public async Task Committed_sales_plan_two_departures_and_delivery_share_owner_state()
    {
        var source = new CustomerOrder(new("co"), new("c"), new("rel"), new("co-number"))
            .AddLine(new(new("co-line"), new("product"), Q(10))).Accept(new("a"), DateTimeOffset.UnixEpoch);
        var tx = new Tx { CustomerSource = source }; var ct = TestContext.Current.CancellationToken; var time = DateTimeOffset.UtcNow;
        var auth = new SalesAuth(); var parties = new Parties(); var products = new Products();
        var derived = await new DeriveSalesOrder(new Access(), auth, parties, products, tx).ExecuteAsync(source.Id, new("customer-v1"), "derive", ct);
        Assert.Equal(DerivedOrderCode.Success, derived.Code); Assert.Null(derived.Order!.Commitment);
        tx.Source = derived.Order.SetPrice(new("sales-line"), new(10, new("IRR")));
        var committed = await new CommitSalesOrder(new Access(), auth, parties, products, auth, tx, TimeProvider.System, tx).ExecuteAsync(new("so"), derived.Version, "commit", ct);
        Assert.Equal(CommitSalesOrderCode.Success, committed.Code); Assert.Equal("sales-v1", committed.Version!.OpaqueValue);
        var planning = new PlanFulfillment(new Access(), new PlanAuth(), new Warehouses(), tx);
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, (await planning.ExecuteAsync(new("so"), new("sales-v1"), new("wh"), [new(new("l"), "sales-line", Q(11))], ct)).Code);
        Assert.Equal(PlanFulfillmentCode.BusinessPrecondition, (await planning.ExecuteAsync(new("so"), new("sales-v1"), new("wh"), [new(new("l"), "wrong-line", Q(1))], ct)).Code);
        Assert.Null(tx.Plan); Assert.Equal(12, tx.OnHand);
        var plan = await planning.ExecuteAsync(new("so"), committed.Version, new("wh"), [new(new("l"), "sales-line", Q(10))], ct);
        Assert.Equal(PlanFulfillmentCode.Success, plan.Code); Assert.Same(plan.Fulfillment, tx.Plan); Assert.Equal("v1", plan.Version!.OpaqueValue);
        var progress = new ReadFulfillmentProgress(new Access(), new ProgressAuth(), tx);
        var initial = await progress.ExecuteAsync("so", "sales-line", ct); Assert.Equal(FulfillmentProgressState.Planned, Assert.Single(initial.View!.Parts).State);
        var departure = new RecordStockDeparture(new Access(), new Auth(), new Destination(), tx);
        var history = new ReadDeliveryHistory(new Access(), new ReadAuth(), tx);
        Assert.Equal(DeliveryReadCode.NotFound, (await history.ByFulfillmentAsync(tx.Plan!.Id, ct)).Code);
        var first = await departure.ExecuteAsync(tx.Plan!.Id, tx.Plan.Lines[0].Id, plan.Version, "a", tx.Plan.WarehouseId, Q(4), time, [], ct);
        Assert.Equal(DepartureCode.Success, first.Code); Assert.Equal("product", first.Departure!.GoodId); Assert.Equal(4, tx.Departed); Assert.Equal(8, tx.OnHand);
        Assert.Equal(4, Assert.Single((await progress.ExecuteAsync("so", "sales-line", ct)).View!.Parts).Departed.Amount);
        var second = await departure.ExecuteAsync(tx.Plan.Id, tx.Plan.Lines[0].Id, first.Version, "b", tx.Plan.WarehouseId, Q(6), time, [], ct);
        Assert.True(second.InProgress); Assert.Equal(0, tx.Deliveries);
        Assert.Equal(FulfillmentProgressState.InProgress, Assert.Single((await progress.ExecuteAsync("so", "sales-line", ct)).View!.Parts).State);
        Assert.Equal(DeliveryReadCode.NotFound, (await history.ByFulfillmentAsync(tx.Plan.Id, ct)).Code);
        var delivery = new RecordSuccessfulDelivery(new Access(), new DeliveryAuth(), new Historical(), tx);
        var result = await delivery.ExecuteAsync(tx.Plan.Id, second.Version, "delivery", "receiver", time, ct);
        Assert.Equal(DeliveryCode.Success, result.Code); Assert.True(result.Completed); Assert.Equal("sales-line", Assert.Single(result.Delivery!.Lines).SalesOrderLineId);
        Assert.Equal(result.Delivery.Id, result.Document!.Delivery.Id); Assert.Equal(1, tx.Deliveries);
        Assert.Equal(FulfillmentProgressState.Completed, Assert.Single((await progress.ExecuteAsync("so", "sales-line", ct)).View!.Parts).State);
        Assert.Equal(result.Delivery.Id, (await history.ByFulfillmentAsync(tx.Plan.Id, ct)).Delivery!.Id);
        Assert.Equal(result.Document.Id, (await history.ByDeliveryAsync(result.Delivery.Id, ct)).Document!.Id);
        Assert.Equal(result.Delivery.Id, (await history.ByDocumentAsync(result.Document.Id, ct)).Delivery!.Id);
        Assert.Equal(result.Document.Id, (await history.ByNumberAsync(result.Document.Number, ct)).Document!.Id);
        Assert.True((await departure.ExecuteAsync(tx.Plan.Id, tx.Plan.Lines[0].Id, plan.Version, "a", tx.Plan.WarehouseId, Q(4), time, [], ct)).Replayed);
        Assert.True((await delivery.ExecuteAsync(tx.Plan.Id, second.Version, "delivery", "receiver", time, ct)).Replayed);
        Assert.Equal(DepartureCode.IdempotencyConflict, (await departure.ExecuteAsync(tx.Plan.Id, tx.Plan.Lines[0].Id, plan.Version, "a", tx.Plan.WarehouseId, Q(5), time, [], ct)).Code);
        Assert.Equal(DeliveryCode.BusinessPrecondition, (await delivery.ExecuteAsync(tx.Plan.Id, result.Version, "new-delivery", "receiver", time, ct)).Code);
        Assert.Equal(1, tx.Deliveries); Assert.Equal(2, tx.Writes); Assert.Equal(2, tx.OnHand);
    }
    [Fact] public async Task Two_departures_then_delivery_use_real_coordinators_and_one_document()
    {
        var tx = new Tx(); var departure = new RecordStockDeparture(new Access(), new Auth(), new Destination(), tx);
        var delivery = new RecordSuccessfulDelivery(new Access(), new DeliveryAuth(), new Historical(), tx); var when = DateTimeOffset.UtcNow; var ct = TestContext.Current.CancellationToken;
        Assert.Equal(DepartureCode.Success, (await departure.ExecuteAsync(new("f"), new("l"), new("v1"), "a", "wh", Q(4), when, [], ct)).Code);
        Assert.Equal(DeliveryCode.BusinessPrecondition, (await delivery.ExecuteAsync(new("f"), new("v2"), "delivery", "receiver", when, ct)).Code);
        var full = await departure.ExecuteAsync(new("f"), new("l"), new("v2"), "b", "wh", Q(6), when, [], ct);
        Assert.True(full.InProgress); Assert.Equal(0, tx.Deliveries);
        var result = await delivery.ExecuteAsync(new("f"), new("v3"), "delivery", "receiver", when, ct);
        Assert.Equal(DeliveryCode.Success, result.Code); Assert.True(result.Completed); Assert.Equal("v4", result.Version!.OpaqueValue);
        Assert.Equal(result.Delivery!.Id, result.Document!.Delivery.Id); Assert.Equal(10, Assert.Single(result.Delivery.Lines).Quantity.Amount); Assert.Equal(1, tx.Deliveries);
        Assert.True((await delivery.ExecuteAsync(new("f"), new("v3"), "delivery", "receiver", when, ct)).Replayed); Assert.Equal(1, tx.Deliveries);
    }
    [Fact] public async Task Partial_then_remaining_departure_uses_updated_facts_and_replay_does_not_deduct()
    {
        var tx = new Tx(); var service = new RecordStockDeparture(new Access(), new Auth(), new Destination(), tx); var time = DateTimeOffset.UtcNow; var ct = TestContext.Current.CancellationToken;
        var first = await service.ExecuteAsync(new("f"), new("l"), new("v1"), "first", "wh", Q(4), time, [], ct);
        Assert.Equal(DepartureCode.Success, first.Code); Assert.Equal("v2", first.Version!.OpaqueValue); Assert.Equal(4, tx.Departed); Assert.Equal(8, tx.OnHand);
        Assert.Equal(DepartureCode.StaleConflict, (await service.ExecuteAsync(new("f"), new("l"), new("v1"), "second", "wh", Q(6), time, [], ct)).Code);
        Assert.Equal(DepartureCode.BusinessPrecondition, (await service.ExecuteAsync(new("f"), new("l"), new("v2"), "second", "wh", Q(7), time, [], ct)).Code);
        var second = await service.ExecuteAsync(new("f"), new("l"), new("v2"), "second", "wh", Q(6), time, [], ct);
        Assert.Equal(DepartureCode.Success, second.Code); Assert.True(second.InProgress); Assert.Equal("v3", second.Version!.OpaqueValue); Assert.Equal(10, tx.Departed); Assert.Equal(2, tx.OnHand);
        Assert.True((await service.ExecuteAsync(new("f"), new("l"), new("v1"), "first", "wh", Q(4), time, [], ct)).Replayed);
        Assert.Equal(DepartureCode.IdempotencyConflict, (await service.ExecuteAsync(new("f"), new("l"), new("v1"), "first", "wh", Q(5), time, [], ct)).Code); Assert.Equal(2, tx.Writes);
    }
}
