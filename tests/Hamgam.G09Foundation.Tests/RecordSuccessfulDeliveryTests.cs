using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Domain;
using Hamgam.Sales.Domain;
using Xunit;

public class RecordSuccessfulDeliveryTests
{
    [Fact] public void Transaction_departure_material_is_scoped_and_summed_per_line()
    {
        var company=new CompanyId("c");
        var plan=PlannedFulfillment.Restore(new("f"),new("n"),company,"so","wh",
            [new(new("l1"),"sl1",Q(2)),new(new("l2"),"sl2",Q(3))],[],null);
        StockDeparture D(string id,string line,decimal amount,string warehouse="wh",string owner="c") =>
            new(new(id),new(owner),"f",line,"good",warehouse,Q(amount),new("a"),DateTimeOffset.UnixEpoch,[]);
        var facts=SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(company,plan,[D("d1","l1",2),D("d2","l2",2)]);
        Assert.Equal(2,facts[0].Departed.Amount); Assert.Equal(2,facts[1].Departed.Amount);
        Assert.Throws<InvalidOperationException>(()=>DeliveryEligibility.Calculate("receiver",facts.Select(x=>new DeliveryLineInput(x.Id,x.Allocated,x.Departed))));
        Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(company,plan,[D("d3","l1",1,"other")]));
        Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(company,plan,[D("d4","l1",1,owner:"foreign")]));
        var differentGood=new StockDeparture(new("d5"),company,"f","l1","other-good","wh",Q(1),new("a"),DateTimeOffset.UnixEpoch,[]);
        Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(company,plan,[D("d6","l1",1),differentGood]));
    }
    [Fact] public void Delivery_departures_must_match_the_immutable_committed_good()
    {
        var company=new CompanyId("c");
        var plan=PlannedFulfillment.Restore(new("f"),new("n"),company,"so","wh",[new(new("l"),"sl",Q(2))],[],null);
        var line=new CommittedSalesLine(new("sl"),new("cl"),new("good"),Q(2),new(5,new("IRR")),CommittedProductKind.Good);
        StockDeparture D(string good)=>new(new("d"),company,"f","l",good,"wh",Q(2),new("a"),DateTimeOffset.UnixEpoch,[]);
        SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(plan,[line],[D("good")]);
        Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(plan,[line],[D("other")]));
        Assert.Throws<InvalidOperationException>(()=>SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(plan,[line with { ProductKind=CommittedProductKind.Service }],[D("good")]));
    }
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("a"), new("c"))); }
    private sealed class Auth(bool allow = true) : IDeliveryAuthorizer { public ValueTask<bool> CanDeliverAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allow); }
    private sealed class Destination(byte[]? content) : IHistoricalDestinationAuthority { public ValueTask<HistoricalDestinationSnapshot?> ReadVerifiedAsync(CompanyId c, FulfillmentId f, CancellationToken ct) => ValueTask.FromResult(content is null ? null : new HistoricalDestinationSnapshot(content)); }
    private sealed class ThrowingDestination : IHistoricalDestinationAuthority { public ValueTask<HistoricalDestinationSnapshot?> ReadVerifiedAsync(CompanyId c, FulfillmentId f, CancellationToken ct) => throw new InvalidOperationException("provider unavailable"); }
    private static Quantity Q(decimal n) => new(n, new("kg"));
    private sealed class Tx : IDeliveryTransaction
    {
        public DeliveryOwnerFacts Facts = new(new("c"), new("f"), true, false, [new(new("l"), "sl", Q(10), Q(10))], new("delivery"), new("document"), new("number"));
        public bool Unknown, MissingVersion, Mismatch, InvokeBeforeReplay, RepeatDecision; public int Calls; private DeliveryResult? saved; private string? request;
        public async ValueTask<DeliveryResult> ExecuteAsync(CompanyId c, ActorId a, FulfillmentId f, FulfillmentVersion v, string key, string receiver, DateTimeOffset occurrence, Func<DeliveryOwnerFacts, CancellationToken, ValueTask<DeliveryResult>> decide, CancellationToken ct)
        {
            if (Unknown) throw new InvalidOperationException();
            var canonical = $"{c.Value}|{a.Value}|{f.Value}|{v.OpaqueValue}|{key}|{receiver}|{occurrence:O}";
            if (saved is not null) { if (InvokeBeforeReplay) await decide(Facts with { InProgress = false },ct); return canonical == request ? saved with { Replayed = true } : new(DeliveryCode.IdempotencyConflict); }
            if (v.OpaqueValue != "v1") return new(DeliveryCode.StaleConflict);
            Calls++; var result = await decide(Facts, ct); if (RepeatDecision) result = await decide(Facts, ct);
            if (result.Code != DeliveryCode.Success) return result;
            if (Mismatch) return result with { Document = new(new("wrong"), new("number"), new SuccessfulDelivery(new("other"), c, f, receiver, result.Delivery!.Destination, a, occurrence, result.Delivery.Lines)) };
            saved = result with { Version = MissingVersion ? null : new("v2") }; request = canonical; return saved;
        }
    }
    [Fact] public async Task Replay_after_invoked_rejected_callback_is_unknown()
    {
        var tx=new Tx();var service=Service(tx);var time=DateTimeOffset.UtcNow;var ct=TestContext.Current.CancellationToken;
        Assert.Equal(DeliveryCode.Success,(await service.ExecuteAsync(new("f"),new("v1"),"key","receiver",time,ct)).Code);
        tx.InvokeBeforeReplay=true;
        Assert.Equal(DeliveryCode.UnknownOutcome,(await service.ExecuteAsync(new("f"),new("v1"),"key","receiver",time,ct)).Code);
    }
    [Fact] public async Task Fresh_result_after_repeated_callback_is_unknown()
    {
        var tx=new Tx { RepeatDecision=true };
        Assert.Equal(DeliveryCode.UnknownOutcome,(await Service(tx).ExecuteAsync(new("f"),new("v1"),"key","receiver",DateTimeOffset.UtcNow,TestContext.Current.CancellationToken)).Code);
    }
    [Fact] public async Task Destination_provider_failure_is_not_a_business_rejection()
    {
        var tx=new Tx();var service=new RecordSuccessfulDelivery(new Access(),new Auth(),new ThrowingDestination(),tx);
        Assert.Equal(DeliveryCode.UnknownOutcome,(await service.ExecuteAsync(new("f"),new("v1"),"key","receiver",DateTimeOffset.UtcNow,TestContext.Current.CancellationToken)).Code);
    }
    private static RecordSuccessfulDelivery Service(Tx tx, byte[]? address = null, bool allow = true) => new(new Access(), new Auth(allow), new Destination(address ?? [1, 2]), tx);
    [Fact] public async Task Fully_departed_creates_matching_document_and_replays_original_outcome()
    {
        var tx = new Tx(); byte[] snapshot = [1, 2]; var service = Service(tx, snapshot); var time = DateTimeOffset.UtcNow; var ct = TestContext.Current.CancellationToken;
        var r = await service.ExecuteAsync(new("f"), new("v1"), "key", "receiver", time, ct);
        Assert.Equal(DeliveryCode.Success, r.Code); Assert.True(r.Completed); Assert.Equal("v2", r.Version!.OpaqueValue);
        Assert.Equal(r.Delivery!.Id, r.Document!.Delivery.Id); Assert.Equal("sl", Assert.Single(r.Delivery.Lines).SalesOrderLineId); Assert.Equal(10, r.Delivery.Lines[0].Quantity.Amount);
        snapshot[0] = 99; Assert.Equal(1, r.Delivery.Destination.Content[0]);
        Assert.True((await service.ExecuteAsync(new("f"), new("v1"), "key", "receiver", time, ct)).Replayed); Assert.Equal(1, tx.Calls);
        Assert.Equal(DeliveryCode.IdempotencyConflict, (await service.ExecuteAsync(new("f"), new("v1"), "key", "another", time, ct)).Code); Assert.Equal(1, tx.Calls);
    }
    [Fact] public async Task Invalid_state_source_and_context_fail_without_delivery()
    {
        var tx = new Tx(); var service = Service(tx); var time = DateTimeOffset.UtcNow; var ct = TestContext.Current.CancellationToken;
        tx.Facts = tx.Facts with { Lines = [new(new("l"), "sl", Q(10), Q(9))] }; Assert.Equal(DeliveryCode.BusinessPrecondition, (await service.ExecuteAsync(new("f"), new("v1"), "k", "r", time, ct)).Code);
        tx.Facts = tx.Facts with { InProgress = false }; Assert.Equal(DeliveryCode.BusinessPrecondition, (await service.ExecuteAsync(new("f"), new("v1"), "k", "r", time, ct)).Code);
        tx.Facts = tx.Facts with { InProgress = true, HasDelivery = true }; Assert.Equal(DeliveryCode.BusinessPrecondition, (await service.ExecuteAsync(new("f"), new("v1"), "k", "r", time, ct)).Code);
        tx.Facts = tx.Facts with { Company = new("foreign") }; Assert.Equal(DeliveryCode.NotFound, (await service.ExecuteAsync(new("f"), new("v1"), "k", "r", time, ct)).Code);
        Assert.Equal(DeliveryCode.InvalidInput, (await service.ExecuteAsync(new("f"), new("v1"), "k", "", time, ct)).Code);
        Assert.Equal(DeliveryCode.StaleConflict, (await service.ExecuteAsync(new("f"), new("stale"), "k", "r", time, ct)).Code);
        Assert.Equal(DeliveryCode.Unauthorized, (await Service(tx, allow: false).ExecuteAsync(new("f"), new("v1"), "k", "r", time, ct)).Code);
    }
    [Fact] public async Task Invalid_receiver_or_unavailable_document_number_creates_no_result()
    {
        var tx = new Tx();
        var service = Service(tx);
        var ct = TestContext.Current.CancellationToken;
        var time = DateTimeOffset.UtcNow;
        Assert.Equal(DeliveryCode.InvalidInput,(await service.ExecuteAsync(new("f"),new("v1"),"key","   ",time,ct)).Code);
        Assert.Equal(DeliveryCode.InvalidReceiver,(await service.ExecuteAsync(new("f"),new("v1"),"key",new string('a',201),time,ct)).Code);
        Assert.Equal(DeliveryCode.InvalidReceiver,(await service.ExecuteAsync(new("f"),new("v1"),"key","a\u007fb",time,ct)).Code);
        tx.Facts = tx.Facts with { NewDocumentNumber = null };
        var withoutNumber = await service.ExecuteAsync(new("f"),new("v1"),"key","Receiver",time,ct);
        Assert.Equal(DeliveryCode.TechnicalFailure,withoutNumber.Code);
        Assert.Null(withoutNumber.Delivery);
        Assert.Null(withoutNumber.Document);
        Assert.False(withoutNumber.Completed);
    }

    [Fact] public async Task Missing_historical_content_mismatch_and_uncertainty_do_not_fabricate_success()
    {
        var tx = new Tx(); var ct = TestContext.Current.CancellationToken; var time = DateTimeOffset.UtcNow;
        var unbound = new RecordSuccessfulDelivery(new Access(), new Auth(), new Destination(null), tx);
        Assert.Equal(DeliveryCode.TechnicalFailure, (await unbound.ExecuteAsync(new("f"), new("v1"), "k", "r", time, ct)).Code);
        tx.Mismatch = true; Assert.Equal(DeliveryCode.UnknownOutcome, (await Service(tx).ExecuteAsync(new("f"), new("v1"), "k", "r", time, ct)).Code);
        tx.Mismatch = false; tx.MissingVersion = true; Assert.Equal(DeliveryCode.UnknownOutcome, (await Service(tx).ExecuteAsync(new("f"), new("v1"), "k", "r", time, ct)).Code);
        tx.Unknown = true; Assert.Equal(DeliveryCode.UnknownOutcome, (await Service(tx).ExecuteAsync(new("f"), new("v1"), "k", "r", time, ct)).Code);
    }
}
