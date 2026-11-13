using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Domain;
using Xunit;

public class SequentialDepartureTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("a"), new("c"))); }
    private sealed class Auth : IDepartureAuthorizer { public ValueTask<bool> CanDepartAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class Destination : IFulfillmentDestinationAuthority { public ValueTask<bool?> HasCompleteSnapshotAsync(CompanyId c, FulfillmentId f, CancellationToken ct) => ValueTask.FromResult<bool?>(true); }
    private static Quantity Q(decimal n) => new(n, new("kg"));
    private sealed class DeliveryAuth : IDeliveryAuthorizer { public ValueTask<bool> CanDeliverAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class Historical : IHistoricalDestinationAuthority { public ValueTask<HistoricalDestinationSnapshot?> ReadVerifiedAsync(CompanyId c, FulfillmentId f, CancellationToken ct) => ValueTask.FromResult<HistoricalDestinationSnapshot?>(new([1])); }
    private sealed class Tx : IStockDepartureTransaction, IDeliveryTransaction
    {
        public decimal Departed, OnHand = 12; public int Version = 1, Writes;
        private readonly Dictionary<string, (string Version, decimal Amount, DateTimeOffset When, DepartureResult Result)> outcomes = new();
        public int Deliveries; private DeliveryResult? delivered; private string? deliveryRequest;
        public async ValueTask<DeliveryResult> ExecuteAsync(CompanyId c, ActorId a, FulfillmentId f, FulfillmentVersion v, string key, string receiver, DateTimeOffset occurrence, Func<DeliveryOwnerFacts, CancellationToken, ValueTask<DeliveryResult>> decide, CancellationToken ct)
        {
            var request = $"{v.OpaqueValue}|{key}|{receiver}|{occurrence:O}";
            if (delivered is not null && deliveryRequest == request) return delivered with { Replayed = true };
            if (v.OpaqueValue != $"v{Version}") return new(DeliveryCode.StaleConflict);
            var facts = new DeliveryOwnerFacts(c, f, Departed > 0, Deliveries != 0, [new(new("l"), "sales-line", Q(10), Q(Departed))], new("delivery"), new("document"), new("number"));
            var result = await decide(facts, ct); if (result.Code != DeliveryCode.Success) return result;
            Deliveries++; Version++; deliveryRequest = request; delivered = result with { Version = new($"v{Version}") }; return delivered;
        }
        public async ValueTask<DepartureResult> ExecuteAsync(CompanyId c, ActorId a, FulfillmentId f, FulfillmentLineId l, FulfillmentVersion v, string key, string wh, Quantity q, DateTimeOffset when, IReadOnlyList<ReservationConsumption> mapping, Func<DepartureOwnerFacts, CancellationToken, ValueTask<DepartureResult>> decide, CancellationToken ct)
        {
            if (outcomes.TryGetValue(key, out var old)) return old.Version == v.OpaqueValue && old.Amount == q.Amount && old.When == when ? old.Result with { Replayed = true } : new(DepartureCode.IdempotencyConflict);
            if (v.OpaqueValue != $"v{Version}") return new(DepartureCode.StaleConflict);
            var facts = new DepartureOwnerFacts(c, f, l, "good", wh, true, Q(10), Q(Departed), Q(OnHand), ReservationPolicy.Optional, [], new($"d{Version}"));
            var r = await decide(facts, ct); if (r.Code != DepartureCode.Success) return r;
            Departed += q.Amount; OnHand -= q.Amount; Writes++; Version++;
            var recorded = r with { Version = new($"v{Version}") }; outcomes.Add(key, (v.OpaqueValue, q.Amount, when, recorded)); return recorded;
        }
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
