using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public sealed class CustomerOrderRejectionTests
{
    private static readonly CompanyId A = new("A"), B = new("B");
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(IEffectiveContext? context) : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult(context); }
    private sealed class Auth(bool allowed) : ISalesRejectAuthorizer { public ValueTask<bool> CanRejectAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class FixedClock : TimeProvider { public override DateTimeOffset GetUtcNow() => new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero); }
    private sealed class InvalidSuccess : ICustomerOrderRejectionTransaction
    {
        public ValueTask<RejectOrderOutcome> ExecuteAsync(CompanyId company, ActorId actor, string key, RejectOrderRequest request, TimeProvider clock, CancellationToken ct)
            => ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.Success));
    }
    private sealed class IncorrectAttribution(string decisionActor, string? decisionReason) : ICustomerOrderRejectionTransaction
    {
        public ValueTask<RejectOrderOutcome> ExecuteAsync(CompanyId company, ActorId actor, string key, RejectOrderRequest request, TimeProvider clock, CancellationToken ct)
        {
            var order = new CustomerOrder(request.Id, company, new("relationship"), new("number"));
            return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.Success, order.Reject(new ActorId(decisionActor), clock.GetUtcNow(), decisionReason)));
        }
    }
    // Test-only transaction: one scoped order and replay record, no durable guarantees.
    private sealed class Transaction : ICustomerOrderRejectionTransaction
    {
        public CustomerOrder Order = new(new("id"), A, new("relationship"), new("number"));
        public int Calls, Commits; public bool Fail, Unknown; private (CompanyId Company, ActorId Actor, string Key, RejectOrderRequest Request, CustomerOrder Order)? recorded;
        public ValueTask<RejectOrderOutcome> ExecuteAsync(CompanyId company, ActorId actor, string key, RejectOrderRequest request, TimeProvider clock, CancellationToken ct)
        {
            Calls++;
            if (recorded is { } r && r.Company == company && r.Actor == actor && r.Key == key)
                return ValueTask.FromResult(r.Request == request ? new RejectOrderOutcome(RejectOrderOutcomeCode.Success, r.Order, true) : new RejectOrderOutcome(RejectOrderOutcomeCode.IdempotencyConflict));
            if (company != Order.Company || request.Id != Order.Id) return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.NotFound));
            if (request.ExpectedVersion.OpaqueValue != "v1") return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.StaleConflict));
            if (Order.State != CustomerOrderState.Open) return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.BusinessPrecondition));
            if (Fail) return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.TechnicalFailure));
            if (Unknown) return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.UnknownOutcome));
            var next = Order.Reject(actor, clock.GetUtcNow(), request.Reason);
            Order = next; recorded = (company, actor, key, request, next); Commits++;
            return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.Success, next));
        }
    }
    private static RejectCustomerOrder Service(Transaction tx, CompanyId? company = null, bool allow = true) => new(new Access(new Context(new("actor"), company ?? A)), new Auth(allow), tx, new FixedClock());
    [Theory] [InlineData(null)] [InlineData("reason")]
    public async Task Open_empty_order_rejects_with_immutable_attributed_decision(string? reason)
    {
        var tx = new Transaction(); var before = tx.Order; var result = await Service(tx).ExecuteAsync(new("id"), new("v1"), "key", reason, TestContext.Current.CancellationToken);
        Assert.Equal(RejectCustomerOrderCode.Success, result.Code); Assert.Equal(CustomerOrderState.Open, before.State); Assert.Null(before.Rejection);
        Assert.Equal(CustomerOrderState.Rejected, tx.Order.State); Assert.Same(tx.Order, result.Order); Assert.Equal(new ActorId("actor"), tx.Order.Rejection!.Actor);
        Assert.Equal(new FixedClock().GetUtcNow(), tx.Order.Rejection.At); Assert.Equal(reason, tx.Order.Rejection.Reason); Assert.Equal(1, tx.Commits);
        Assert.Null(typeof(CustomerOrder).GetProperty("Rejection")!.SetMethod); Assert.Null(typeof(CustomerOrderRejection).GetProperty("Reason")!.SetMethod);
        Assert.Null(typeof(CustomerOrder).GetProperty("SalesOrder")); Assert.Null(typeof(CustomerOrder).GetProperty("Commitment"));
    }
    [Fact] public void Final_rejection_cannot_repeat_or_reopen()
    {
        var original = new Transaction().Order; var rejected = original.Reject(new("actor"), DateTimeOffset.UnixEpoch, "why");
        Assert.Throws<InvalidOperationException>(() => rejected.Reject(new("other"), DateTimeOffset.UnixEpoch));
        Assert.Equal("why", rejected.Rejection!.Reason); Assert.Equal(CustomerOrderState.Rejected, rejected.State); Assert.Null(typeof(CustomerOrder).GetProperty("State")!.SetMethod);
        Assert.Throws<InvalidOperationException>(() => rejected.Accept(new("actor"), DateTimeOffset.UnixEpoch)); Assert.Null(typeof(CustomerOrder).GetMethod("Reopen"));
    }
    [Fact] public async Task Context_authorization_company_and_version_fail_closed()
    {
        var tx = new Transaction(); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(RejectCustomerOrderCode.ContextUnavailable, (await new RejectCustomerOrder(new Access(null), new Auth(true), tx, new FixedClock()).ExecuteAsync(new("id"), new("v1"), "key", null, ct)).Code);
        Assert.Equal(RejectCustomerOrderCode.Unauthorized, (await Service(tx, allow: false).ExecuteAsync(new("id"), new("v1"), "key", null, ct)).Code);
        Assert.Equal(0, tx.Calls);
        Assert.Equal(RejectCustomerOrderCode.InvalidInput, (await Service(tx).ExecuteAsync(new("id"), null, "key", null, ct)).Code);
        Assert.Equal(RejectCustomerOrderCode.InvalidInput, (await Service(tx).ExecuteAsync(new("id"), new("v1"), null, null, ct)).Code);
        Assert.Equal(RejectCustomerOrderCode.NotFound, (await Service(tx, B).ExecuteAsync(new("id"), new("v1"), "key", null, ct)).Code);
        Assert.Equal(RejectCustomerOrderCode.StaleConflict, (await Service(tx).ExecuteAsync(new("id"), new("stale"), "key", null, ct)).Code);
        Assert.Equal(CustomerOrderState.Open, tx.Order.State); Assert.Equal(0, tx.Commits);
    }
    [Fact] public async Task Failures_and_unknown_outcomes_do_not_report_success()
    {
        var tx = new Transaction { Fail = true }; var ct = TestContext.Current.CancellationToken;
        Assert.Equal(RejectCustomerOrderCode.TechnicalFailure, (await Service(tx).ExecuteAsync(new("id"), new("v1"), "key", null, ct)).Code);
        tx.Fail = false; tx.Unknown = true; var unknown = await Service(tx).ExecuteAsync(new("id"), new("v1"), "key", null, ct);
        Assert.Equal(RejectCustomerOrderCode.UnknownOutcome, unknown.Code); Assert.Null(unknown.Order); Assert.Equal(0, tx.Commits);
    }
    [Fact] public async Task Malformed_success_after_dispatch_preserves_unknown_commit_outcome()
    {
        var service = new RejectCustomerOrder(new Access(new Context(new("actor"), A)), new Auth(true), new InvalidSuccess(), new FixedClock());
        var result = await service.ExecuteAsync(new("id"), new("v1"), "key", null, TestContext.Current.CancellationToken);
        Assert.Equal(RejectCustomerOrderCode.UnknownOutcome, result.Code); Assert.Null(result.Order); Assert.False(result.Replayed);
    }
    [Theory]
    [InlineData("different-actor", "reason", "reason")]
    [InlineData("actor", "reason", "altered")]
    [InlineData("actor", null, "fabricated")]
    [InlineData("actor", "reason", null)]
    public async Task Success_with_incorrect_actor_or_reason_is_unknown(string decisionActor, string? requestReason, string? decisionReason)
    {
        var service = new RejectCustomerOrder(new Access(new Context(new("actor"), A)), new Auth(true), new IncorrectAttribution(decisionActor, decisionReason), new FixedClock());
        var result = await service.ExecuteAsync(new("id"), new("v1"), "key", requestReason, TestContext.Current.CancellationToken);
        Assert.Equal(RejectCustomerOrderCode.UnknownOutcome, result.Code); Assert.Null(result.Order); Assert.False(result.Replayed);
    }
    [Fact] public async Task Test_transaction_replays_same_request_conflicts_on_change_and_does_not_repeat_final_decision()
    {
        var tx = new Transaction(); var svc = Service(tx); var ct = TestContext.Current.CancellationToken;
        var first = await svc.ExecuteAsync(new("id"), new("v1"), "key", "reason", ct);
        var replay = await svc.ExecuteAsync(new("id"), new("v1"), "key", "reason", ct);
        Assert.Equal(RejectCustomerOrderCode.Success, first.Code); Assert.True(replay.Replayed); Assert.Same(first.Order, replay.Order);
        Assert.Equal(RejectCustomerOrderCode.IdempotencyConflict, (await svc.ExecuteAsync(new("id"), new("v1"), "key", "other", ct)).Code);
        Assert.Equal(RejectCustomerOrderCode.BusinessPrecondition, (await svc.ExecuteAsync(new("id"), new("v1"), "new-key", null, ct)).Code);
        Assert.Equal(1, tx.Commits);
    }
}
