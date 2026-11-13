using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Xunit;

public class CancelFulfillmentTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(bool missing = false) : IEffectiveContextAccessor
    { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(missing ? null : new Context(new("actor"), new("c"))); }
    private sealed class Auth(bool allowed = true) : ICancelFulfillmentAuthorizer
    { public ValueTask<bool> CanCancelAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Tx(PlannedFulfillment order) : ICancelFulfillmentTransaction
    {
        public PlannedFulfillment Current = order; public bool Planned = true; public bool Unknown;
        public CancellationInventoryEvidence? Evidence = new([], []); public int Calls;
        private CancelFulfillmentResult? recorded; private string? recordedReason;
        public async ValueTask<CancelFulfillmentResult> ExecuteAsync(CompanyId c, ActorId a, FulfillmentId id, FulfillmentVersion v, string key, string reason,
            Func<PlannedFulfillment, bool, CancellationInventoryEvidence?, CancellationToken, ValueTask<CancelFulfillmentResult>> decide, CancellationToken ct)
        {
            if (Unknown) throw new InvalidOperationException();
            if (recorded is not null) return recordedReason == reason ? recorded with { Replayed = true } : new(CancelFulfillmentCode.IdempotencyConflict);
            if (v.OpaqueValue != "v1") return new(CancelFulfillmentCode.StaleConflict);
            Calls++; var result = await decide(Current, Planned, Evidence, ct);
            if (result.Code == CancelFulfillmentCode.Success) { Current = result.Fulfillment!; recordedReason = reason; recorded = result with { Version = new("v2") }; return recorded; }
            return result;
        }
    }
    private static PlannedFulfillment Plan(string company = "c") => PlannedFulfillment.Create(new("f"), new("n"), new(company), "so", "wh", [new(new("line"), "source", new(1, new("kg")))], [new("so", "source", new(company), true, true, new(10, new("kg")), new(0, new("kg")))]);
    private static CancelPlannedFulfillment Service(Tx? tx, bool allowed = true, bool missing = false) => new(new Access(missing), new Auth(allowed), tx, TimeProvider.System);
    [Fact] public async Task Cancellation_records_final_fact_and_replay_does_not_execute_again()
    {
        var tx = new Tx(Plan()); var service = Service(tx); var ct = TestContext.Current.CancellationToken;
        var result = await service.ExecuteAsync(new("f"), new("v1"), "key", "reason", ct);
        Assert.Equal(CancelFulfillmentCode.Success, result.Code); Assert.Equal("v2", result.Version!.OpaqueValue);
        Assert.Equal("so", result.Fulfillment!.SalesOrderId); Assert.Equal("actor", result.Fulfillment.Cancellation!.Actor.Value);
        Assert.Throws<InvalidOperationException>(() => result.Fulfillment.ChangeWarehouse("other", new("actor"), DateTimeOffset.UtcNow));
        var replay = await service.ExecuteAsync(new("f"), new("v1"), "key", "reason", ct);
        Assert.True(replay.Replayed); Assert.Equal(result.Fulfillment.Cancellation, replay.Fulfillment!.Cancellation); Assert.Equal(1, tx.Calls);
        Assert.Equal(CancelFulfillmentCode.IdempotencyConflict, (await service.ExecuteAsync(new("f"), new("v1"), "key", "different", ct)).Code);
        Assert.Equal(1, tx.Calls);
    }
    [Fact] public async Task Requires_exact_authoritative_release_or_confirmed_absence()
    {
        var item = new CancellationReservation("r", new(2, new("kg"))); var tx = new Tx(Plan()); var service = Service(tx); var ct = TestContext.Current.CancellationToken;
        tx.Evidence = new([item], []); Assert.Equal(CancelFulfillmentCode.BusinessPrecondition, (await service.ExecuteAsync(new("f"), new("v1"), "k", "reason", ct)).Code);
        Assert.Null(tx.Current.Cancellation);
        tx.Evidence = null; Assert.Equal(CancelFulfillmentCode.TechnicalFailure, (await service.ExecuteAsync(new("f"), new("v1"), "k", "reason", ct)).Code);
        tx.Evidence = new([item], [item]); Assert.Equal(CancelFulfillmentCode.Success, (await service.ExecuteAsync(new("f"), new("v1"), "k", "reason", ct)).Code);
    }
    [Fact] public async Task Rejects_departure_foreign_company_stale_denial_and_unavailable_transaction()
    {
        var ct = TestContext.Current.CancellationToken; var tx = new Tx(Plan()) { Planned = false };
        Assert.Equal(CancelFulfillmentCode.BusinessPrecondition, (await Service(tx).ExecuteAsync(new("f"), new("v1"), "k", "r", ct)).Code);
        Assert.Equal(CancelFulfillmentCode.StaleConflict, (await Service(tx).ExecuteAsync(new("f"), new("old"), "k", "r", ct)).Code);
        Assert.Equal(CancelFulfillmentCode.NotFound, (await Service(new Tx(Plan("foreign"))).ExecuteAsync(new("f"), new("v1"), "k", "r", ct)).Code);
        Assert.Equal(CancelFulfillmentCode.Unauthorized, (await Service(tx, allowed: false).ExecuteAsync(new("f"), new("v1"), "k", "r", ct)).Code);
        Assert.Equal(CancelFulfillmentCode.ContextUnavailable, (await Service(tx, missing: true).ExecuteAsync(new("f"), new("v1"), "k", "r", ct)).Code);
        Assert.Equal(CancelFulfillmentCode.TechnicalFailure, (await Service(null).ExecuteAsync(new("f"), new("v1"), "k", "r", ct)).Code);
        tx.Unknown = true; Assert.Equal(CancelFulfillmentCode.UnknownOutcome, (await Service(tx).ExecuteAsync(new("f"), new("v1"), "k", "r", ct)).Code);
        Assert.Null(tx.Current.Cancellation);
    }
    [Fact] public async Task Final_cancellation_cannot_be_repeated_and_cancellation_token_propagates()
    {
        var cancelled = Plan().Cancel(new("actor"), DateTimeOffset.UtcNow, "reason");
        var tx = new Tx(cancelled); var service = Service(tx);
        Assert.Equal(CancelFulfillmentCode.BusinessPrecondition, (await service.ExecuteAsync(new("f"), new("v1"), "k", "reason", TestContext.Current.CancellationToken)).Code);
        using var source = new CancellationTokenSource(); source.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await service.ExecuteAsync(new("f"), new("v1"), "k", "reason", source.Token));
    }
}
