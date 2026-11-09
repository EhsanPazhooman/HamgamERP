using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public sealed class CustomerOrderHistoryTests
{
    private static readonly CompanyId A = new("A"), B = new("B");
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(IEffectiveContext? c) : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult(c); }
    private sealed class Auth(bool allowed) : ISalesCreateAuthorizer, ISalesRejectAuthorizer, ISalesReadAuthorizer
    {
        public ValueTask<bool> CanCreateCustomerOrderAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed);
        public ValueTask<bool> CanRejectAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed);
        public ValueTask<bool> CanReadCustomerOrdersAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed);
    }
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => new(2026, 2, 3, 4, 5, 6, TimeSpan.Zero); }
    private sealed class Issuer : ICustomerOrderNumberIssuer { public int Calls; public ValueTask<CustomerOrderBusinessNumber?> IssueAsync(CompanyId c, CancellationToken ct) { Calls++; return ValueTask.FromResult<CustomerOrderBusinessNumber?>(new("number")); } }
    private sealed class Ids : ICustomerOrderIdGenerator { public CustomerOrderId NewId() => new("id"); }
    private sealed class Relationships : ICustomerRelationshipStore
    {
        public int Calls;
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) { Calls++; return ValueTask.FromResult<CustomerRelationship?>(new(id, new PartyReference.Person(new("person")), c)); }
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c, PartyReference p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c, CustomerRelationshipState? s, int l, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship r, CancellationToken ct) => throw new NotSupportedException();
    }
    // Single-threaded test double; no SQL, durability, production replay scope or concurrency claim.
    private sealed class Store : ICustomerOrderStore, ICustomerOrderReader, ICustomerOrderRejectionTransaction
    {
        public CustomerOrder? Order; public int Version, Writes, Reads; public bool Fail, Unknown, UnknownAfterCommit, ForeignResponse;
        private (CompanyId Company, ActorId Actor, string Key, RejectOrderRequest Request, CustomerOrder Result)? replay;
        public ValueTask<CreateOrderStoreResult> TryCreateAsync(CustomerOrder o, CancellationToken ct) { if (Order is not null) return ValueTask.FromResult(CreateOrderStoreResult.DuplicateId); Order = o; Version = 1; Writes++; return ValueTask.FromResult(CreateOrderStoreResult.Created); }
        public ValueTask<CustomerOrder?> FindByIdAsync(CompanyId c, CustomerOrderId id, CancellationToken ct) { Reads++; return ValueTask.FromResult(Order is { } o && (ForeignResponse || o.Company == c) && o.Id == id ? o : null); }
        public ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId c, CustomerOrderBusinessNumber n, CancellationToken ct) { Reads++; return ValueTask.FromResult(Order is { } o && (ForeignResponse || o.Company == c) && o.BusinessNumber == n ? o : null); }
        public ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId c, CustomerOrderId? after, int limit, CancellationToken ct) { Reads++; IReadOnlyList<CustomerOrder> rows = Order is { } o && (ForeignResponse || o.Company == c) && (after is null || StringComparer.Ordinal.Compare(o.Id.Value, after.Value) > 0) ? new[] { o } : Array.Empty<CustomerOrder>(); return ValueTask.FromResult(rows); }
        public ValueTask<RejectOrderOutcome> ExecuteAsync(CompanyId c, ActorId actor, string key, RejectOrderRequest request, TimeProvider clock, CancellationToken ct)
        {
            if (replay is { } r && r.Company == c && r.Actor == actor && r.Key == key) return ValueTask.FromResult(r.Request == request ? new RejectOrderOutcome(RejectOrderOutcomeCode.Success, r.Result, true) : new RejectOrderOutcome(RejectOrderOutcomeCode.IdempotencyConflict));
            if (Order is not { } current || current.Company != c || current.Id != request.Id) return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.NotFound));
            if (request.ExpectedVersion.OpaqueValue != $"v{Version}") return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.StaleConflict));
            if (current.State != CustomerOrderState.Open) return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.BusinessPrecondition));
            if (Fail) return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.TechnicalFailure));
            if (Unknown && !UnknownAfterCommit) return ValueTask.FromResult(new RejectOrderOutcome(RejectOrderOutcomeCode.UnknownOutcome));
            var rejected = current.Reject(actor, clock.GetUtcNow(), request.Reason);
            Order = rejected; Version++; Writes++; replay = (c, actor, key, request, rejected);
            return ValueTask.FromResult(Unknown ? new RejectOrderOutcome(RejectOrderOutcomeCode.UnknownOutcome) : new RejectOrderOutcome(RejectOrderOutcomeCode.Success, rejected));
        }
    }
    private sealed class Fixture
    {
        public readonly Store Store = new(); public readonly Issuer Issuer = new(); public readonly Relationships Party = new(); public readonly Clock Clock = new();
        public readonly Access Context = new(new Context(new("actor"), A)); public readonly Auth Allow = new(true);
        public CreateEmptyCustomerOrder Creator() => new(Context, Allow, Party, Issuer, new Ids(), Store);
        public RejectCustomerOrder Rejector() => new(Context, Allow, Store, Clock);
        public ReadCustomerOrders Reader(CompanyId? c = null, bool allowed = true) => new(new Access(new Context(new("reader"), c ?? A)), new Auth(allowed), Store);
    }
    [Theory] [InlineData(null)] [InlineData("  reason\0\n ")]
    public async Task Created_order_rejection_and_reads_preserve_actual_immutable_history(string? reason)
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        var created = await f.Creator().ExecuteAsync(new("relationship"), ct); Assert.Equal(CreateCustomerOrderCode.Success, created.Code);
        var open = await f.Reader().ByIdAsync(new("id"), ct); Assert.Equal(CustomerOrderState.Open, open.Value!.State); Assert.Null(open.Value.Rejection);
        var openPage = await f.Reader().PageAsync(5, null, ct); var openItem = Assert.Single(openPage.Value!.Items); Assert.Equal(CustomerOrderState.Open, openItem.State); Assert.Null(openItem.Rejection);
        var result = await f.Rejector().ExecuteAsync(new("id"), new("v1"), "key", reason, ct); Assert.Equal(RejectCustomerOrderCode.Success, result.Code);
        var id = await f.Reader().ByIdAsync(new("id"), ct); var number = await f.Reader().ByNumberAsync(new("number"), ct);
        Assert.Equal(CustomerOrderReadCode.Success, id.Code); Assert.Equal(id.Value, number.Value); Assert.Equal(CustomerOrderState.Rejected, id.Value!.State);
        Assert.Equal("id", id.Value.Id.Value); Assert.Equal(A, id.Value.Company); Assert.Equal("number", id.Value.BusinessNumber.Value); Assert.Equal("relationship", id.Value.Relationship.Value);
        Assert.Equal(new ActorId("actor"), id.Value.Rejection!.Actor); Assert.Equal(f.Clock.GetUtcNow(), id.Value.Rejection.At); Assert.Equal(reason, id.Value.Rejection.Reason); Assert.Equal(0, id.Value.LineCount);
        Assert.Equal(2, f.Store.Version); Assert.Equal(2, f.Store.Writes); Assert.Equal(1, f.Issuer.Calls); Assert.Equal(1, f.Party.Calls);
        Assert.Null(typeof(EmptyCustomerOrderView).GetProperty("Rejection")!.SetMethod); Assert.Null(typeof(CustomerOrderRejection).GetProperty("Reason")!.SetMethod);
        Assert.Null(typeof(EmptyCustomerOrderView).GetProperty("Acceptance")); Assert.Null(typeof(EmptyCustomerOrderView).GetProperty("Commitment"));
    }
    [Fact] public async Task Replay_finality_and_scoped_reads_preserve_one_decision()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken; await f.Creator().ExecuteAsync(new("relationship"), ct);
        var first = await f.Rejector().ExecuteAsync(new("id"), new("v1"), "key", "why", ct);
        var replay = await f.Rejector().ExecuteAsync(new("id"), new("v1"), "key", "why", ct); Assert.True(replay.Replayed); Assert.Same(first.Order, replay.Order);
        Assert.Equal(RejectCustomerOrderCode.BusinessPrecondition, (await f.Rejector().ExecuteAsync(new("id"), new("v2"), "other", null, ct)).Code);
        var denied = await f.Reader(allowed: false).ByIdAsync(new("id"), ct); Assert.Equal(CustomerOrderReadCode.Unauthorized, denied.Code); Assert.Null(denied.Value);
        var foreign = await f.Reader(B).ByNumberAsync(new("number"), ct); Assert.Equal(CustomerOrderReadCode.NotFound, foreign.Code); Assert.Null(foreign.Value);
        f.Store.ForeignResponse = true; foreign = await f.Reader(B).ByIdAsync(new("id"), ct); Assert.Equal(CustomerOrderReadCode.NotFound, foreign.Code); Assert.Null(foreign.Value);
        var page = await f.Reader().PageAsync(5, null, ct); var row = Assert.Single(page.Value!.Items); Assert.Equal(CustomerOrderState.Rejected, row.State); Assert.Equal("why", row.Rejection!.Reason);
        Assert.Equal(2, f.Store.Version); Assert.Equal(2, f.Store.Writes); Assert.Equal(1, f.Issuer.Calls); Assert.Equal(1, f.Party.Calls);
    }
    [Theory] [InlineData(false)] [InlineData(true)]
    public async Task Failed_and_unknown_rejection_only_expose_committed_state(bool afterCommit)
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken; await f.Creator().ExecuteAsync(new("relationship"), ct);
        f.Store.Fail = true; var failed = await f.Rejector().ExecuteAsync(new("id"), new("v1"), "key", null, ct); Assert.Equal(RejectCustomerOrderCode.TechnicalFailure, failed.Code);
        var open = await f.Reader().ByIdAsync(new("id"), ct); Assert.Equal(CustomerOrderState.Open, open.Value!.State); Assert.Null(open.Value.Rejection);
        f.Store.Fail = false; f.Store.Unknown = true; f.Store.UnknownAfterCommit = afterCommit;
        var unknown = await f.Rejector().ExecuteAsync(new("id"), new("v1"), "key", null, ct); Assert.Equal(RejectCustomerOrderCode.UnknownOutcome, unknown.Code); Assert.Null(unknown.Order);
        var observed = await f.Reader().ByIdAsync(new("id"), ct);
        Assert.Equal(afterCommit ? CustomerOrderState.Rejected : CustomerOrderState.Open, observed.Value!.State);
        if (afterCommit) Assert.NotNull(observed.Value.Rejection); else Assert.Null(observed.Value.Rejection);
    }
}
