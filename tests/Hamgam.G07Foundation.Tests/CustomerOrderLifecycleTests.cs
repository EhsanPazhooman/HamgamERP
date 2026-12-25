using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public sealed class CustomerOrderLifecycleTests
{
    private static readonly CompanyId Company = new("company");
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(IEffectiveContext? value) : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult(value); }
    private sealed class Auth(bool allowed) : ISalesOrderActionAuthorizer, ISalesCreateAuthorizer, ISalesReadAuthorizer
    {
        public ValueTask<bool> CanMaintainAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed);
        public ValueTask<bool> CanAcceptAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed);
        public ValueTask<bool> CanCreateCustomerOrderAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed);
        public ValueTask<bool> CanReadCustomerOrdersAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed);
    }
    private sealed class PartyStore : ICustomerRelationshipStore
    {
        public CustomerRelationship? Value = new(new("rel"), new PartyReference.Person(new("party")), Company);
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) => ValueTask.FromResult(Value);
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c, PartyReference p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c, CustomerRelationshipState? s, int l, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship r, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class ProductStore : IProductStore
    {
        public Hamgam.Product.Domain.Product? Value = new(new("product"), Company, ProductKind.Good,uom:new("unit"));
        public ValueTask<Hamgam.Product.Domain.Product?> FindAsync(CompanyId c, ProductId id, CancellationToken ct) => ValueTask.FromResult(Value);
        public ValueTask<bool> TryCreateAsync(Hamgam.Product.Domain.Product p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<Hamgam.Product.Domain.Product>> ListAsync(CompanyId c, ProductId? a, int l, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Prerequisites(bool allowed) : ICustomerOrderAcceptancePrerequisites { public ValueTask<bool> IsSatisfiedAsync(IEffectiveContext c, CustomerOrder o, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Issuer : ICustomerOrderNumberIssuer { public int Calls; public Action? OnIssue; public ValueTask<CustomerOrderBusinessNumber?> IssueAsync(CompanyId c, CancellationToken ct) { Calls++; OnIssue?.Invoke(); return ValueTask.FromResult<CustomerOrderBusinessNumber?>(new("number")); } }
    private sealed class Ids : ICustomerOrderIdGenerator { public CustomerOrderId NewId() => new("order"); }
    // Deliberately malformed test seam: a replay must not invoke the decision callback.
    private sealed class ReexecuteAsReplay(CustomerOrder open) : ICustomerOrderAcceptanceTransaction
    {
        public async ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId company, CustomerOrderId id, CustomerOrderVersion version, string key, Func<CustomerOrder, CancellationToken, ValueTask<CustomerOrderActionResult>> decide, CancellationToken ct)
        {
            await decide(open, ct);
            return new(CustomerOrderActionCode.Success, open.Accept(new("actor"), DateTimeOffset.UnixEpoch), true);
        }
    }
    // Test-only serialized model: it does not establish SQL concurrency or durable replay.
    private sealed class Store : ICustomerOrderStore, ICustomerOrderReader, ICustomerOrderMaintenanceTransaction, ICustomerOrderAcceptanceTransaction
    {
        public CustomerOrder? Order; public int Version = 1; public bool Malformed; public bool Unknown; public bool Leak; public bool OmitAcceptanceVersion; public string? ClosedAcceptanceKey; public int Calls;
        private readonly Dictionary<string, (CustomerOrderId Id, CustomerOrderVersion Version, CustomerOrderActionResult Result)> outcomes = new();
        public ValueTask<CreateOrderStoreResult> TryCreateAsync(CustomerOrder o, CancellationToken ct) { Order = o; return ValueTask.FromResult(CreateOrderStoreResult.Created); }
        public ValueTask<CustomerOrder?> FindByIdAsync(CompanyId c, CustomerOrderId id, CancellationToken ct) => ValueTask.FromResult(Order?.Company == c && Order.Id == id ? Order : null);
        public ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId c, CustomerOrderBusinessNumber n, CancellationToken ct) => ValueTask.FromResult(Order?.Company == c && Order.BusinessNumber == n ? Order : null);
        public ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId c, CustomerOrderId? a, int l, CancellationToken ct) => ValueTask.FromResult<IReadOnlyList<CustomerOrder>>(Order?.Company == c ? new[] { Order } : Array.Empty<CustomerOrder>());
        public async ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId c, CustomerOrderId id, CustomerOrderVersion version, Func<CustomerOrder, CancellationToken, ValueTask<CustomerOrderActionResult>> action, CancellationToken ct)
        {
            Calls++;
            if (Leak) return new(CustomerOrderActionCode.NotFound, new CustomerOrder(new("foreign"), new("other"), new("rel"), new("secret")), true);
            if (Unknown) return new(CustomerOrderActionCode.UnknownOutcome);
            if (Malformed) return new(CustomerOrderActionCode.Success);
            if (Order is null || Order.Company != c || Order.Id != id) return new(CustomerOrderActionCode.NotFound);
            if (version.OpaqueValue != Version.ToString()) return new(CustomerOrderActionCode.StaleConflict);
            var result = await action(Order, ct);
            if (result.Code == CustomerOrderActionCode.Success) { Order = result.Order; Version++; }
            return result;
        }
        public async ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId c, CustomerOrderId id, CustomerOrderVersion version, string key, Func<CustomerOrder, CancellationToken, ValueTask<CustomerOrderActionResult>> action, CancellationToken ct)
        {
            if(key==ClosedAcceptanceKey) return new(CustomerOrderActionCode.NotApplied);
            var scoped = c.Value + ":" + key;
            if (outcomes.TryGetValue(scoped, out var previous)) return previous.Id == id && previous.Version == version ? previous.Result with { Replayed = true } : new(CustomerOrderActionCode.IdempotencyConflict);
            var result = await ExecuteAsync(c, id, version, action, ct);
            if (result.Code == CustomerOrderActionCode.Success) { result=result with { Version=OmitAcceptanceVersion ? null : new(Version.ToString()) }; outcomes[scoped] = (id, version, result); }
            return result;
        }
    }
    private sealed class Fixture
    {
        public readonly Store Store = new(); public readonly PartyStore Party = new(); public readonly ProductStore Products = new(); public readonly Issuer Issuer = new();
        public readonly Access Access = new(new Context(new("actor"), Company)); public readonly Auth Auth = new(true);
        public CustomerOrderActions Actions(ICustomerOrderAcceptancePrerequisites? p) => new(Access, Auth, Party, Products, p, Store, Store, TimeProvider.System);
        public CreateEmptyCustomerOrder Create() => new(Access, Auth, Party, Issuer, new Ids(), Store, Products);
    }
    private static CustomerOrderLine Line(string id, decimal amount = 1) => new(new(id), new("product"), new(amount, new("unit")));
    [Fact] public async Task Closed_acceptance_key_keeps_the_authoritative_terminal_outcome()
    {
        var f=new Fixture(); var ct=TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"),new[] { Line("line") },ct);
        f.Store.ClosedAcceptanceKey="closed-key";
        var result=await f.Actions(new Prerequisites(true)).AcceptAsync(new("order"),new("1"),"closed-key",ct);
        Assert.Equal(CustomerOrderActionCode.NotApplied,result.Code);
        Assert.Null(result.Order);
        Assert.Equal(CustomerOrderState.Open,f.Store.Order!.State);
        Assert.Equal(0,f.Store.Calls);
    }
    [Fact] public async Task Acceptance_without_authoritative_version_remains_unknown()
    {
        var f=new Fixture(); var ct=TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"),new[] { Line("line") },ct);
        f.Store.OmitAcceptanceVersion=true;
        var result=await f.Actions(new Prerequisites(true)).AcceptAsync(new("order"),new("1"),"key",ct);
        Assert.Equal(CustomerOrderActionCode.UnknownOutcome,result.Code);
        Assert.Null(result.Order);
    }
    [Fact] public async Task Populated_create_preserves_independent_repeated_product_lines_and_reads()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        var created = await f.Create().ExecuteAsync(new("rel"), new[] { Line("a"), Line("b", 2) }, ct);
        Assert.Equal(CreateCustomerOrderCode.Success, created.Code); Assert.Equal(2, created.Order!.Lines.Count);
        Assert.NotEqual(created.Order.Lines[0].Id, created.Order.Lines[1].Id);
        var read = await new ReadCustomerOrders(f.Access, f.Auth, f.Store).ByIdAsync(created.Order.Id, ct);
        Assert.Equal(2, read.Value!.LineCount); Assert.Equal("b", read.Value.Lines[1].Id.Value); Assert.Null(read.Value.Acceptance);
    }
    [Fact] public async Task Create_fails_closed_for_invalid_or_foreign_product_before_issuance()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        f.Products.Value = new(new("product"), new("foreign"), ProductKind.Good);
        Assert.Equal(CreateCustomerOrderCode.InvalidInput, (await f.Create().ExecuteAsync(new("rel"), new[] { Line("a") }, ct)).Code);
        f.Products.Value = null;
        Assert.Equal(CreateCustomerOrderCode.InvalidInput, (await f.Create().ExecuteAsync(new("rel"), new[] { Line("a") }, ct)).Code);
        Assert.Equal(0, f.Issuer.Calls); Assert.Null(f.Store.Order);
        Assert.Throws<ArgumentOutOfRangeException>(() => Line("a", 0));
    }
    [Fact] public async Task Create_uses_the_validated_line_snapshot_when_caller_changes_input_during_issuance()
    {
        var f = new Fixture(); var lines = new List<CustomerOrderLine> { Line("a") };
        f.Issuer.OnIssue = () => lines.Add(new(new("b"), new("unvalidated-product"), new(1, new("unit"))));
        var result = await f.Create().ExecuteAsync(new("rel"), lines, TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.Success, result.Code);
        Assert.Single(result.Order!.Lines); Assert.Equal("product", result.Order.Lines[0].Product.Value);
    }
    [Fact] public async Task Maintenance_adds_edits_and_deletes_last_line_with_version_guards()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"), ct); var actions = f.Actions(new Prerequisites(true));
        Assert.Equal(CustomerOrderActionCode.StaleConflict, (await actions.MaintainAsync(new("order"), new("bad"), new(CustomerOrderEditKind.AddLine, Line: Line("a")), ct)).Code);
        Assert.Equal(CustomerOrderActionCode.Success, (await actions.MaintainAsync(new("order"), new("1"), new(CustomerOrderEditKind.AddLine, Line: new(new("a"),new("product"),new(1,new("wrong")))), ct)).Code);
        Assert.Equal(new UomId("unit"),f.Store.Order!.Lines[0].Quantity.Uom);
        Assert.Equal(CustomerOrderActionCode.Success, (await actions.MaintainAsync(new("order"), new("2"), new(CustomerOrderEditKind.EditLine, Line: Line("a", 3)), ct)).Code);
        Assert.Equal(3, f.Store.Order!.Lines[0].Quantity.Amount);
        Assert.Equal(CustomerOrderActionCode.Success, (await actions.MaintainAsync(new("order"), new("3"), new(CustomerOrderEditKind.DeleteLine, LineId: new("a")), ct)).Code);
        Assert.Empty(f.Store.Order!.Lines);
    }
    [Fact] public async Task Acceptance_validates_current_relationship_products_and_prerequisites()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"), new[] { Line("a") }, ct);
        f.Party.Value = f.Party.Value!.Inactivate(new("actor"), TimeProvider.System);
        Assert.Equal(CustomerOrderActionCode.BusinessPrecondition, (await f.Actions(new Prerequisites(true)).AcceptAsync(new("order"), new("1"), "key", ct)).Code);
        f.Party.Value = f.Party.Value.Reactivate(new("actor"), TimeProvider.System); f.Products.Value = null;
        Assert.Equal(CustomerOrderActionCode.BusinessPrecondition, (await f.Actions(new Prerequisites(true)).AcceptAsync(new("order"), new("1"), "key", ct)).Code);
        f.Products.Value = new(new("product"), Company, ProductKind.Good,uom:new("unit"));
        Assert.Equal(CustomerOrderActionCode.BusinessPrecondition, (await f.Actions(new Prerequisites(false)).AcceptAsync(new("order"), new("1"), "key", ct)).Code);
        Assert.Equal(CustomerOrderActionCode.TechnicalFailure, (await f.Actions(null).AcceptAsync(new("order"), new("1"), "key", ct)).Code);
        Assert.Equal(CustomerOrderState.Open, f.Store.Order!.State);
    }
    [Fact] public async Task Accepted_order_is_final_and_decision_is_readable_without_downstream_facts()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"), new[] { Line("a") }, ct);
        var result = await f.Actions(new Prerequisites(true)).AcceptAsync(new("order"), new("1"), "key", ct);
        Assert.Equal(CustomerOrderActionCode.Success, result.Code); Assert.Equal("actor", result.Order!.Acceptance!.Actor.Value);
        Assert.Equal(CustomerOrderState.Accepted, result.Order.State); Assert.Null(result.Order.Rejection);
        Assert.Throws<InvalidOperationException>(() => result.Order.DeleteLine(new("a")));
        Assert.Throws<InvalidOperationException>(() => result.Order.Reject(new("actor"), DateTimeOffset.UnixEpoch));
        var read = await new ReadCustomerOrders(f.Access, f.Auth, f.Store).ByNumberAsync(new("number"), ct);
        Assert.Equal(result.Order.Acceptance, read.Value!.Acceptance); Assert.Single(read.Value.Lines);
        Assert.Null(typeof(CustomerOrder).GetProperty("SalesOrder")); Assert.Null(typeof(CustomerOrder).GetProperty("Commitment"));
    }
    [Fact] public async Task Empty_acceptance_and_malformed_or_unknown_store_outcomes_never_succeed()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"), ct); var actions = f.Actions(new Prerequisites(true));
        Assert.Equal(CustomerOrderActionCode.BusinessPrecondition, (await actions.AcceptAsync(new("order"), new("1"), "key", ct)).Code);
        f.Store.Malformed = true;
        Assert.Equal(CustomerOrderActionCode.UnknownOutcome, (await actions.AcceptAsync(new("order"), new("1"), "key", ct)).Code);
        f.Store.Malformed = false; f.Store.Unknown = true;
        Assert.Equal(CustomerOrderActionCode.UnknownOutcome, (await actions.MaintainAsync(new("order"), new("1"), new(CustomerOrderEditKind.AddLine, Line: Line("a")), ct)).Code);
    }
    [Fact] public async Task Test_transaction_replays_acceptance_and_conflicts_on_changed_request()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"), new[] { Line("a") }, ct);
        var actions = f.Actions(new Prerequisites(true));
        var first = await actions.AcceptAsync(new("order"), new("1"), "key", ct);
        var replay = await actions.AcceptAsync(new("order"), new("1"), "key", ct);
        Assert.Equal(CustomerOrderActionCode.Success, first.Code); Assert.True(replay.Replayed);
        Assert.Same(first.Order, replay.Order); Assert.Equal(2, f.Store.Version);
        Assert.Equal(CustomerOrderActionCode.IdempotencyConflict, (await actions.AcceptAsync(new("order"), new("2"), "key", ct)).Code);
        Assert.Equal(CustomerOrderActionCode.BusinessPrecondition, (await actions.AcceptAsync(new("order"), new("2"), "new-key", ct)).Code);
    }
    [Fact] public async Task Recorded_acceptance_replay_does_not_require_current_prerequisite_provider()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"), new[] { Line("a") }, ct);
        var first = await f.Actions(new Prerequisites(true)).AcceptAsync(new("order"), new("1"), "key", ct);
        var replay = await f.Actions(null).AcceptAsync(new("order"), new("1"), "key", ct);
        Assert.Equal(CustomerOrderActionCode.Success, first.Code);
        Assert.Equal(CustomerOrderActionCode.Success, replay.Code); Assert.True(replay.Replayed);
        Assert.Same(first.Order, replay.Order); Assert.Equal(2, f.Store.Version);
    }
    [Fact] public async Task Claimed_replay_that_invokes_the_decision_callback_is_unknown_not_success()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"), new[] { Line("a") }, ct);
        var actions = new CustomerOrderActions(f.Access, f.Auth, f.Party, f.Products, null, f.Store, new ReexecuteAsReplay(f.Store.Order!), TimeProvider.System);
        var result = await actions.AcceptAsync(new("order"), new("1"), "key", ct);
        Assert.Equal(CustomerOrderActionCode.UnknownOutcome, result.Code);
        Assert.Null(result.Order); Assert.False(result.Replayed);
        Assert.Equal(CustomerOrderState.Open, f.Store.Order!.State);
    }
    [Fact] public async Task Unauthorized_missing_context_and_foreign_company_fail_closed()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"), new[] { Line("a") }, ct);
        CustomerOrderActions Service(IEffectiveContextAccessor? access, ISalesOrderActionAuthorizer? auth) => new(access, auth, f.Party, f.Products, new Prerequisites(true), f.Store, f.Store, TimeProvider.System);
        Assert.Equal(CustomerOrderActionCode.ContextUnavailable, (await Service(new Access(null), f.Auth).AcceptAsync(new("order"), new("1"), "k", ct)).Code);
        Assert.Equal(CustomerOrderActionCode.Unauthorized, (await Service(f.Access, new Auth(false)).MaintainAsync(new("order"), new("1"), new(CustomerOrderEditKind.DeleteLine, LineId: new("a")), ct)).Code);
        Assert.Equal(0, f.Store.Calls);
        Assert.Equal(CustomerOrderActionCode.NotFound, (await Service(new Access(new Context(new("actor"), new("other"))), f.Auth).AcceptAsync(new("order"), new("1"), "k", ct)).Code);
        Assert.Equal(CustomerOrderState.Open, f.Store.Order!.State);
    }
    [Fact] public async Task Failed_transaction_results_do_not_disclose_untrusted_order_or_replay_flag()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"), new[] { Line("a") }, ct); f.Store.Leak = true;
        var actions = f.Actions(new Prerequisites(true));
        var maintained = await actions.MaintainAsync(new("order"), new("1"), new(CustomerOrderEditKind.AddLine, Line: Line("b")), ct);
        var accepted = await actions.AcceptAsync(new("order"), new("1"), "key", ct);
        Assert.Equal(CustomerOrderActionCode.NotFound, maintained.Code); Assert.Null(maintained.Order); Assert.False(maintained.Replayed);
        Assert.Equal(CustomerOrderActionCode.NotFound, accepted.Code); Assert.Null(accepted.Order); Assert.False(accepted.Replayed);
    }
    [Fact] public async Task Relationship_change_requires_same_company_and_preserves_order_identity()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Create().ExecuteAsync(new("rel"), ct); var actions = f.Actions(new Prerequisites(true));
        f.Party.Value = new(new("other-rel"), new PartyReference.Person(new("party")), new("foreign"));
        var edit = new CustomerOrderEdit(CustomerOrderEditKind.ChangeRelationship, Relationship: new("other-rel"));
        Assert.Equal(CustomerOrderActionCode.InvalidInput, (await actions.MaintainAsync(new("order"), new("1"), edit, ct)).Code);
        Assert.Equal("rel", f.Store.Order!.Relationship.Value);
        f.Party.Value = new(new("other-rel"), new PartyReference.Person(new("party")), Company);
        var result = await actions.MaintainAsync(new("order"), new("1"), edit, ct);
        Assert.Equal(CustomerOrderActionCode.Success, result.Code);
        Assert.Equal("other-rel", result.Order!.Relationship.Value);
        Assert.Equal("order", result.Order.Id.Value); Assert.Equal("number", result.Order.BusinessNumber.Value);
    }
}
