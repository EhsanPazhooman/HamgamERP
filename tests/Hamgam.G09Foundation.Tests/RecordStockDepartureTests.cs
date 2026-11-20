using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Domain;
using Hamgam.Sales.Domain;
using Xunit;

public class RecordStockDepartureTests
{
    [Fact] public void Departure_good_and_unit_must_match_committed_sales_facts()
    {
        var line=new FulfillmentAllocation(new("l"),"sl",Q(2));
        var source=new CommittedSalesLine(new("sl"),new("cl"),new("good"),Q(2),new(5,new("IRR")),CommittedProductKind.Good);
        SqlFulfillmentDepartureCoordinator.ValidateCommittedLine(line,source,"good");
        Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentDepartureCoordinator.ValidateCommittedLine(line,source,"other"));
        Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentDepartureCoordinator.ValidateCommittedLine(line,source with { ProductKind=CommittedProductKind.Service },"good"));
        Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentDepartureCoordinator.ValidateCommittedLine(line,source with { Quantity=new(2,new("other-unit")) },"good"));
    }
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("c"))); }
    private sealed class Auth(bool allowed = true) : IDepartureAuthorizer { public ValueTask<bool> CanDepartAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Destination(bool? ready = true) : IFulfillmentDestinationAuthority { public ValueTask<bool?> HasCompleteSnapshotAsync(CompanyId c, FulfillmentId f, CancellationToken ct) => ValueTask.FromResult(ready); }
    private sealed class PlanReader(PlannedFulfillment plan) : IFulfillmentPlanReader { public ValueTask<PlanFulfillmentResult> FindAsync(CompanyId c,FulfillmentId id,CancellationToken ct)=>ValueTask.FromResult(new PlanFulfillmentResult(PlanFulfillmentCode.Success,plan,new("v"))); }
    [Fact] public async Task Stored_destination_presence_is_not_assumed_complete()
    {
        var plan=PlannedFulfillment.Restore(new("f"),new("number"),new("c"),"so","wh",[new(new("l"),"sl",Q(1))],[],null);
        var ct=TestContext.Current.CancellationToken;
        Assert.False(await new StoredFulfillmentDestinationAuthority(new PlanReader(plan),null).HasCompleteSnapshotAsync(new("c"),new("f"),ct));
        plan=plan.ChangeDestination(new([1],[2]),new("actor"),DateTimeOffset.UnixEpoch);
        Assert.Null(await new StoredFulfillmentDestinationAuthority(new PlanReader(plan),null).HasCompleteSnapshotAsync(new("c"),new("f"),ct));
    }
    private static Quantity Q(decimal amount) => new(amount, new("kg"));
    private sealed class Tx : IStockDepartureTransaction
    {
        public DepartureOwnerFacts Facts = new(new("c"), new("f"), new("l"), "good", "wh", true, Q(10), Q(0), Q(20), ReservationPolicy.Optional, [], new("d"), DestinationReady:true);
        public bool Unknown, InvokeBeforeReplay, RepeatDecision; public int Calls;
        // This partition is a controlled test assumption, not an approved key-scope policy.
        private readonly Dictionary<string, (string Company, string Actor, string Fulfillment, string Line, string Version, string Warehouse, Quantity Quantity, DateTimeOffset Occurrence, ReservationConsumption[] Mapping, DepartureResult Result)> saved = new();
        public async ValueTask<DepartureResult> ExecuteAsync(CompanyId c, ActorId a, FulfillmentId f, FulfillmentLineId l, FulfillmentVersion v, string key, string wh, Quantity q, DateTimeOffset when, IReadOnlyList<ReservationConsumption> mapping, Func<DepartureOwnerFacts, CancellationToken, ValueTask<DepartureResult>> decide, CancellationToken ct)
        {
            if (Unknown) throw new InvalidOperationException();
            if (saved.TryGetValue(key, out var prior)) {
                if (InvokeBeforeReplay) await decide(Facts with { Executable = false },ct);
                return prior.Company == c.Value && prior.Actor == a.Value && prior.Fulfillment == f.Value && prior.Line == l.Value && prior.Version == v.OpaqueValue && prior.Warehouse == wh && prior.Quantity == q && prior.Occurrence == when && prior.Mapping.SequenceEqual(mapping) ? prior.Result with { Replayed = true } : new(DepartureCode.IdempotencyConflict);
            }
            if (v.OpaqueValue != "v1") return new(DepartureCode.StaleConflict);
            Calls++; var r = await decide(Facts, ct); if (RepeatDecision) r = await decide(Facts, ct);
            if (r.Code == DepartureCode.Success) { var outcome = r with { Version = new("v2") }; saved.Add(key, (c.Value, a.Value, f.Value, l.Value, v.OpaqueValue, wh, q, when, mapping.ToArray(), outcome)); return outcome; }
            return r;
        }
    }
    [Fact] public async Task Replay_after_invoked_rejected_callback_is_unknown()
    {
        var tx=new Tx();var service=Service(tx);var time=DateTimeOffset.UtcNow;var ct=TestContext.Current.CancellationToken;
        Assert.Equal(DepartureCode.Success,(await service.ExecuteAsync(new("f"),new("l"),new("v1"),"key","wh",Q(1),time,[],ct)).Code);
        tx.InvokeBeforeReplay=true;
        Assert.Equal(DepartureCode.UnknownOutcome,(await service.ExecuteAsync(new("f"),new("l"),new("v1"),"key","wh",Q(1),time,[],ct)).Code);
    }
    [Fact] public async Task Fresh_result_after_repeated_callback_is_unknown()
    {
        var tx=new Tx { RepeatDecision=true };
        Assert.Equal(DepartureCode.UnknownOutcome,(await Service(tx).ExecuteAsync(new("f"),new("l"),new("v1"),"key","wh",Q(1),DateTimeOffset.UtcNow,[],TestContext.Current.CancellationToken)).Code);
    }
    private static RecordStockDeparture Service(Tx tx, IFulfillmentDestinationAuthority? destination = null, bool allow = true) => new(new Access(), new Auth(allow), destination ?? new Destination(), tx);
    [Fact] public async Task Transaction_bound_destination_result_takes_precedence_over_detached_read()
    {
        var tx=new Tx(); var ct=TestContext.Current.CancellationToken;
        tx.Facts=tx.Facts with { DestinationReady=false };
        Assert.Equal(DepartureCode.BusinessPrecondition,(await Service(tx,new Destination(true)).ExecuteAsync(new("f"),new("l"),new("v1"),"k1","wh",Q(1),DateTimeOffset.UnixEpoch,[],ct)).Code);
        tx.Facts=tx.Facts with { DestinationReady=true };
        Assert.Equal(DepartureCode.Success,(await Service(tx,new Destination(false)).ExecuteAsync(new("f"),new("l"),new("v1"),"k2","wh",Q(1),DateTimeOffset.UnixEpoch,[],ct)).Code);
        tx.Facts=tx.Facts with { DestinationReady=null };
        Assert.Equal(DepartureCode.TechnicalFailure,(await Service(tx,new Destination(true)).ExecuteAsync(new("f"),new("l"),new("v1"),"k3","wh",Q(1),DateTimeOffset.UnixEpoch,[],ct)).Code);
    }
    [Fact] public async Task Valid_partial_departure_replays_original_and_never_reexecutes()
    {
        var tx = new Tx(); var service = Service(tx); var at = DateTimeOffset.UtcNow; var ct = TestContext.Current.CancellationToken;
        var r = await service.ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(4), at, [], ct);
        Assert.Equal(DepartureCode.Success, r.Code); Assert.True(r.InProgress); Assert.Equal("v2", r.Version!.OpaqueValue); Assert.Equal(4, r.Departure!.Quantity.Amount);
        Assert.True((await service.ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(4), at, [], ct)).Replayed);
        Assert.Equal(DepartureCode.IdempotencyConflict, (await service.ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(5), at, [], ct)).Code); Assert.Equal(1, tx.Calls);
    }
    [Fact] public async Task Rejects_caps_stock_destination_warehouse_and_foreign_company()
    {
        var tx = new Tx(); var ct = TestContext.Current.CancellationToken; var when = DateTimeOffset.UtcNow;
        Assert.Equal(DepartureCode.BusinessPrecondition, (await Service(tx).ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(11), when, [], ct)).Code);
        tx.Facts = tx.Facts with { OnHand = Q(2) }; Assert.Equal(DepartureCode.BusinessPrecondition, (await Service(tx).ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(3), when, [], ct)).Code);
        tx.Facts = tx.Facts with { DestinationReady = false }; Assert.Equal(DepartureCode.BusinessPrecondition, (await Service(tx).ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(1), when, [], ct)).Code);
        tx.Facts = tx.Facts with { DestinationReady = null }; Assert.Equal(DepartureCode.TechnicalFailure, (await Service(tx).ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(1), when, [], ct)).Code);
        tx.Facts = tx.Facts with { DestinationReady = true };
        Assert.Equal(DepartureCode.BusinessPrecondition, (await Service(tx).ExecuteAsync(new("f"), new("l"), new("v1"), "k", "other", Q(1), when, [], ct)).Code);
        tx.Facts = tx.Facts with { Company = new("other") }; Assert.Equal(DepartureCode.NotFound, (await Service(tx).ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(1), when, [], ct)).Code);
    }
    [Fact] public async Task Required_reservations_must_match_exact_authoritative_coverage()
    {
        var tx = new Tx(); tx.Facts = tx.Facts with { Policy = ReservationPolicy.Required, Reservations = [new("r", Q(3))] };
        var service = Service(tx); var ct = TestContext.Current.CancellationToken; var when = DateTimeOffset.UtcNow;
        Assert.Equal(DepartureCode.BusinessPrecondition, (await service.ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(3), when, [], ct)).Code);
        Assert.Equal(DepartureCode.BusinessPrecondition, (await service.ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(3), when, [new("other", Q(3))], ct)).Code);
        Assert.Equal(DepartureCode.Success, (await service.ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(3), when, [new("r", Q(3))], ct)).Code);
    }
    [Fact] public async Task Stale_unauthorized_unbound_and_unknown_are_distinct()
    {
        var tx = new Tx(); var ct = TestContext.Current.CancellationToken; var when = DateTimeOffset.UtcNow;
        Assert.Equal(DepartureCode.StaleConflict, (await Service(tx).ExecuteAsync(new("f"), new("l"), new("stale"), "k", "wh", Q(1), when, [], ct)).Code);
        Assert.Equal(DepartureCode.Unauthorized, (await Service(tx, allow: false).ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(1), when, [], ct)).Code);
        var unbound = new RecordStockDeparture(new Access(), new Auth(), null, tx);
        Assert.Equal(DepartureCode.TechnicalFailure, (await unbound.ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(1), when, [], ct)).Code);
        tx.Unknown = true; Assert.Equal(DepartureCode.UnknownOutcome, (await Service(tx).ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(1), when, [], ct)).Code);
    }
    [Fact] public async Task Full_departure_remains_in_progress_and_mappings_are_immutable()
    {
        var tx = new Tx(); var mapping = new List<ReservationConsumption> { new("r", Q(4)) };
        tx.Facts = tx.Facts with { Departed = Q(6), Reservations = [new("r", Q(4))] };
        var result = await Service(tx).ExecuteAsync(new("f"), new("l"), new("v1"), "k", "wh", Q(4), DateTimeOffset.UtcNow, mapping, TestContext.Current.CancellationToken);
        Assert.Equal(DepartureCode.Success, result.Code); Assert.True(result.InProgress); mapping.Clear(); Assert.Single(result.Departure!.Consumption);
        Assert.Throws<NotSupportedException>(() => ((IList<ReservationConsumption>)result.Departure.Consumption).Clear());
    }
}
