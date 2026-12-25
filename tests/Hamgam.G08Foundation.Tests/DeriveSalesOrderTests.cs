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
using Hamgam.Sales.Persistence;
using Xunit;

public class DeriveSalesOrderTests
{
    [Fact] public void Development_number_policy_is_stable_and_does_not_wrap()
    {
        var policy=new CheckpointSalesDraftNumberPolicy();
        Assert.Equal("SO-000001",policy.Format(1).Value);
        Assert.Equal("SO-1000000",policy.Format(1_000_000).Value);
        Assert.Equal(policy.EqualityKey(policy.Format(1)),policy.EqualityKey(policy.Format(1)));
        Assert.NotEqual(policy.EqualityKey(policy.Format(1)),policy.EqualityKey(policy.Format(2)));
        Assert.Throws<ArgumentOutOfRangeException>(()=>policy.Format(0));
    }
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("company"))); }
    private sealed class Auth : IDerivedOrderAuthorizer { public ValueTask<bool> CanDeriveAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class Parties : ICustomerRelationshipStore
    {
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) => ValueTask.FromResult<CustomerRelationship?>(new(id, new PartyReference.Person(new("person")), c));
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c, PartyReference p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c, CustomerRelationshipState? s, int l, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship r, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Products(bool configured = true) : IProductStore
    {
        public ValueTask<Product?> FindAsync(CompanyId c, ProductId id, CancellationToken ct) => ValueTask.FromResult<Product?>(new(id, c, ProductKind.Good, salesUnitPrice: configured ? new(id.Value == "p" ? 10 : 25, new("IRR")) : null));
        public ValueTask<bool> TryCreateAsync(Product p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<Product>> ListAsync(CompanyId c, ProductId? id, int n, CancellationToken ct) => throw new NotSupportedException();
    }
    // Controlled, non-normative fake scope; not an approved partition, durability or concurrency test.
    private sealed class Transaction(CustomerOrder order) : IDerivedOrderTransaction
    {
        private DerivedOrderResult? recorded; private string? recordedKey; private (CompanyId, ActorId, CustomerOrderId, CustomerOrderVersion) request; public int Calls; public bool InProgress; public bool Throw; public bool Clone; public bool Corrupt; public bool MissingVersion; public bool BlankVersion;
        public async ValueTask<DerivedOrderResult> ExecuteAsync(CompanyId company, ActorId actor, CustomerOrderId source, CustomerOrderVersion version, string key, Func<CustomerOrder, DerivedOrderAllocation, CancellationToken, ValueTask<DerivedOrderResult>> decide, CancellationToken ct)
        {
            if (Throw) throw new InvalidOperationException();
            if (InProgress) return new(DerivedOrderCode.InProgress);
            if (recorded is not null && key == recordedKey) return request == (company, actor, source, version) ? recorded with { Replayed = true } : new(DerivedOrderCode.IdempotencyConflict);
            if (version.OpaqueValue != "v1") return new(DerivedOrderCode.StaleConflict);
            if (recorded is not null) return new(DerivedOrderCode.DuplicateSource);
            Calls++;
            var map = order.Lines.ToDictionary(x => x.Id, x => new SalesOrderLineId("so-" + x.Id.Value));
            var result = await decide(order, new(new("so"), new("number"), map), ct);
            if (result.Code == DerivedOrderCode.Success && (Clone || Corrupt)) { var a = new DerivedOrderAllocation(new("so"), new(Corrupt ? "different" : "number"), map); result = result with { Order = SalesOrderDraft.Derive(a.Id, company, a.Number, order, a.LineIds, result.Order!.Lines.ToDictionary(x => x.SourceLineId!, x => x.Price!)) }; }
            if (result.Code == DerivedOrderCode.Success) result = result with { Version = MissingVersion ? null : new(BlankVersion ? "" : "so-created") };
            if (result.Code == DerivedOrderCode.Success) { recorded = result; recordedKey = key; request = (company, actor, source, version); }
            return result;
        }
    }
    private static CustomerOrder Order(bool accepted = true)
    {
        var o = new CustomerOrder(new("co"), new("company"), new("rel"), new("n"))
            .AddLine(new(new("a"), new("p"), new(1, new("kg"))))
            .AddLine(new(new("b"), new("p2"), new(2, new("kg"))));
        return accepted ? o.Accept(new("actor"), DateTimeOffset.UnixEpoch) : o;
    }
    private static DeriveSalesOrder Service(IDerivedOrderTransaction? t) => new(new Access(), new Auth(), new Parties(), new Products(), t);
    [Fact] public async Task Derives_all_lines_and_replays_without_reexecution()
    {
        var tx = new Transaction(Order()); var service = Service(tx);
        var first = await service.ExecuteAsync(new("co"), new("v1"), "key", TestContext.Current.CancellationToken);
        var replay = await service.ExecuteAsync(new("co"), new("v1"), "key", TestContext.Current.CancellationToken);
        Assert.Equal(DerivedOrderCode.Success, first.Code); Assert.Equal(2, first.Order!.Lines.Count);
        Assert.NotEqual(first.Order.Lines[0].SourceLineId, first.Order.Lines[1].SourceLineId);
        Assert.Equal("so-created", first.Version!.OpaqueValue); Assert.Equal(first.Version, replay.Version); Assert.NotEqual("v1", first.Version.OpaqueValue);
        Assert.Equal(new[] {10m,25m}, first.Order.Lines.Select(x=>x.Price!.Amount));
        Assert.Equal(60m, first.Order.Lines.Sum(x=>x.Quantity.Amount*x.Price!.Amount));
        Assert.Equal("10", SalesOrderAmounts.Line(first.Order.Lines[0])!.Amount);
        Assert.Equal("60", SalesOrderAmounts.Total(first.Order.Lines)!.Amount);
        Assert.Null(first.Order.Commitment); Assert.True(replay.Replayed); Assert.Same(first.Order, replay.Order); Assert.Equal(1, tx.Calls);
        Assert.Equal(DerivedOrderCode.DuplicateSource, (await service.ExecuteAsync(new("co"), new("v1"), "other", TestContext.Current.CancellationToken)).Code);
    }
    [Fact] public async Task Missing_product_price_rejects_complete_derivation()
    {
        var tx = new Transaction(Order());
        var service = new DeriveSalesOrder(new Access(), new Auth(), new Parties(), new Products(false), tx);
        var result = await service.ExecuteAsync(new("co"), new("v1"), "key", TestContext.Current.CancellationToken);
        Assert.Equal(DerivedOrderCode.MissingProductPrice, result.Code);
        Assert.Null(result.Order);
    }
    [Fact] public async Task Rejects_open_stale_and_unbound_transactions()
    {
        Assert.Equal(DerivedOrderCode.BusinessPrecondition, (await Service(new Transaction(Order(false))).ExecuteAsync(new("co"), new("v1"), "k", TestContext.Current.CancellationToken)).Code);
        Assert.Equal(DerivedOrderCode.StaleConflict, (await Service(new Transaction(Order())).ExecuteAsync(new("co"), new("old"), "k", TestContext.Current.CancellationToken)).Code);
        Assert.Equal(DerivedOrderCode.TechnicalFailure, (await Service(null).ExecuteAsync(new("co"), new("v1"), "k", TestContext.Current.CancellationToken)).Code);
    }
    [Fact] public async Task Same_key_different_request_conflicts_without_callback()
    {
        var tx = new Transaction(Order()); var service = Service(tx); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(DerivedOrderCode.Success, (await service.ExecuteAsync(new("co"), new("v1"), "k", ct)).Code);
        Assert.Equal(DerivedOrderCode.IdempotencyConflict, (await service.ExecuteAsync(new("co"), new("v2"), "k", ct)).Code);
        Assert.Equal(1, tx.Calls);
        var busy = new Transaction(Order()) { InProgress = true };
        Assert.Equal(DerivedOrderCode.InProgress, (await Service(busy).ExecuteAsync(new("co"), new("v1"), "k", ct)).Code);
        Assert.Equal(0, busy.Calls);
        var uncertain = await Service(new Transaction(Order()) { Throw = true }).ExecuteAsync(new("co"), new("v1"), "k", ct);
        Assert.Equal(DerivedOrderCode.UnknownOutcome, uncertain.Code); Assert.Null(uncertain.Order);
    }    [Fact] public async Task Equivalent_fresh_fact_is_accepted_and_changed_fact_is_unknown()
    {
        var ct = TestContext.Current.CancellationToken;
        Assert.Equal(DerivedOrderCode.Success, (await Service(new Transaction(Order()) { Clone = true }).ExecuteAsync(new("co"), new("v1"), "k", ct)).Code);
        Assert.Equal(DerivedOrderCode.UnknownOutcome, (await Service(new Transaction(Order()) { Corrupt = true }).ExecuteAsync(new("co"), new("v1"), "k", ct)).Code);
    }    [Theory] [InlineData(true, false)] [InlineData(false, true)]
    public async Task Success_without_valid_owner_version_is_unknown(bool missing, bool blank)
    {
        var result = await Service(new Transaction(Order()) { MissingVersion = missing, BlankVersion = blank }).ExecuteAsync(new("co"), new("v1"), "k", TestContext.Current.CancellationToken);
        Assert.Equal(DerivedOrderCode.UnknownOutcome, result.Code); Assert.Null(result.Order); Assert.Null(result.Version);
    }}
