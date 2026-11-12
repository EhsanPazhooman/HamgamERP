using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Contracts;
using Xunit;

public class CommitSalesOrderTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("company"))); }
    private sealed class Auth(bool allowed) : ICommitSalesOrderAuthorizer { public ValueTask<bool> CanCommitAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Prereq(bool allowed) : ISalesCommitPrerequisites { public ValueTask<bool> IsSatisfiedAsync(IEffectiveContext c, SalesOrderDraft d, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Parties(bool active) : ICustomerRelationshipStore
    {
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) { var r = new CustomerRelationship(id, new PartyReference.Person(new("person")), c); return ValueTask.FromResult<CustomerRelationship?>(active ? r : r.Inactivate(new("actor"), TimeProvider.System)); }
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c, PartyReference p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c, CustomerRelationshipState? s, int l, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship r, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Products(int mode) : IProductStore
    {
        public ValueTask<Product?> FindAsync(CompanyId c, ProductId id, CancellationToken ct) => ValueTask.FromResult<Product?>(mode == 1 ? null : new(id, mode == 2 ? new("foreign") : c, ProductKind.Good));
        public ValueTask<bool> TryCreateAsync(Product p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<Product>> ListAsync(CompanyId c, ProductId? id, int n, CancellationToken ct) => throw new NotSupportedException();
    }
    // Controlled non-normative scope; not an approved partition, durability or isolation test.
    private sealed class Tx(SalesOrderDraft draft) : ICommitSalesOrderTransaction
    {
        private CommitSalesOrderResult? saved; private (CompanyId, ActorId, SalesOrderId, string) scope; private SalesOrderVersion? requestVersion; public int Calls; public bool Throw; public bool Clone; public bool Corrupt; public bool InProgress; public bool MissingVersion; public bool BlankVersion;
        public async ValueTask<CommitSalesOrderResult> ExecuteAsync(CompanyId company, ActorId actor, SalesOrderId id, SalesOrderVersion version, string key, Func<SalesOrderDraft, CancellationToken, ValueTask<CommitSalesOrderResult>> decide, CancellationToken ct)
        {
            if (Throw) throw new InvalidOperationException();
            if (saved is not null && scope == (company, actor, id, key)) return requestVersion == version ? saved with { Replayed = true } : new(CommitSalesOrderCode.IdempotencyConflict);
            if (InProgress) return new(CommitSalesOrderCode.InProgress);
            if (version.OpaqueValue != "v1") return new(CommitSalesOrderCode.StaleConflict);
            Calls++; var result = await decide(draft, ct);
            if (result.Code == CommitSalesOrderCode.Success && (Clone || Corrupt)) { var fact = result.Order!.Commitment!; var kinds = new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [new("p")] = CommittedProductKind.Good }; var copy = draft.Commit(new(Corrupt ? "other" : fact.Actor.Value), fact.At, new(new("company"), new("rel"), true, true, new[] { new CustomerOrderProductReference("p") }, fact.Party, kinds)); result = result with { Order = copy }; }
            if (result.Code == CommitSalesOrderCode.Success) result = result with { Version = MissingVersion ? null : new(BlankVersion ? "" : "so-committed") };
            if (result.Code == CommitSalesOrderCode.Success) { saved = result; scope = (company, actor, id, key); requestVersion = version; }
            return result;
        }
    }
    private static CustomerOrder Source() => new CustomerOrder(new("co"), new("company"), new("rel"), new("n"))
        .AddLine(new(new("a"), new("p"), new(1, new("kg"))))
        .AddLine(new(new("b"), new("p"), new(2, new("kg")))).Accept(new("actor"), DateTimeOffset.UnixEpoch);
    private sealed class Sources(CustomerOrder? source) : ICustomerOrderReader
    {
        public ValueTask<CustomerOrder?> FindByIdAsync(CompanyId c, CustomerOrderId id, CancellationToken ct) => ValueTask.FromResult(source);
        public ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId c, CustomerOrderBusinessNumber n, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId c, CustomerOrderId? id, int limit, CancellationToken ct) => throw new NotSupportedException();
    }
    private static SalesOrderDraft Draft(bool price = true, bool mixed = false)
    {
        var source = new CustomerOrder(new("co"), new("company"), new("rel"), new("n"))
            .AddLine(new(new("a"), new("p"), new(1, new("kg"))))
            .AddLine(new(new("b"), new("p"), new(2, new("kg")))).Accept(new("actor"), DateTimeOffset.UnixEpoch);
        var draft = SalesOrderDraft.Derive(new("so"), new("company"), new("n"), source, new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("a")] = new("x"), [new("b")] = new("y") });
        return price ? draft.SetPrice(new("x"), new(10, new("IRR"))).SetPrice(new("y"), new(20, new(mixed ? "USD" : "IRR"))) : draft;
    }
    private static CommitSalesOrder Service(ICommitSalesOrderTransaction? tx, bool auth = true, bool active = true, int product = 0, bool prereq = true) =>
        new(new Access(), new Auth(auth), new Parties(active), new Products(product), new Prereq(prereq), tx, TimeProvider.System, new Sources(Source()));
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    [Fact] public async Task Commits_authoritative_context_and_replays_without_new_action()
    {
        var tx = new Tx(Draft()); var service = Service(tx);
        var first = await service.ExecuteAsync(new("so"), new("v1"), "key", Ct);
        Assert.Equal(CommitSalesOrderCode.Success, first.Code); var order = first.Order!;
        Assert.Equal("person", order.Commitment!.Party!.Id); Assert.Equal(CommittedPartyKind.Person, order.Commitment.Party.Kind);
        Assert.All(order.Commitment.Lines, line => Assert.Equal(CommittedProductKind.Good, line.ProductKind));
        Assert.Equal("actor", order.Commitment.Actor.Value); Assert.Equal(2, order.Commitment.Lines.Count);
        Assert.Throws<InvalidOperationException>(() => order.SetPrice(new("x"), null));
        var replay = await service.ExecuteAsync(new("so"), new("v1"), "key", Ct);
        Assert.Equal("so-committed", first.Version!.OpaqueValue); Assert.NotEqual("v1", first.Version.OpaqueValue); Assert.Equal(first.Version, replay.Version);
        Assert.True(replay.Replayed); Assert.Same(order, replay.Order); Assert.Equal(1, tx.Calls);
        Assert.Equal(CommitSalesOrderCode.IdempotencyConflict, (await service.ExecuteAsync(new("so"), new("v2"), "key", Ct)).Code);
        Assert.Equal(1, tx.Calls);
    }
    [Fact] public async Task Rejects_unmet_action_time_checks_and_incomplete_lines()
    {
        Assert.Equal(CommitSalesOrderCode.Unauthorized, (await Service(new Tx(Draft()), auth: false).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.TechnicalFailure, (await Service(null).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.StaleConflict, (await Service(new Tx(Draft())).ExecuteAsync(new("so"), new("old"), "k", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.BusinessPrecondition, (await Service(new Tx(Draft()), active: false).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.BusinessPrecondition, (await Service(new Tx(Draft()), product: 1).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.BusinessPrecondition, (await Service(new Tx(Draft()), product: 2).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.BusinessPrecondition, (await Service(new Tx(Draft()), prereq: false).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.BusinessPrecondition, (await Service(new Tx(Draft(false))).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.BusinessPrecondition, (await Service(new Tx(Draft(mixed: true))).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.UnknownOutcome, (await Service(new Tx(Draft()) { Throw = true }).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
    }
    [Fact] public async Task Source_is_revalidated_and_failure_does_not_create_commitment()
    {
        var original = Draft(); var tx = new Tx(original);
        CommitSalesOrder Make(CustomerOrder? source) => new(new Access(), new Auth(true), new Parties(true), new Products(0), new Prereq(true), tx, TimeProvider.System, new Sources(source));
        var missing = await Make(null).ExecuteAsync(new("so"), new("v1"), "key", Ct);
        Assert.Equal(CommitSalesOrderCode.BusinessPrecondition, missing.Code); Assert.Null(original.Commitment);
        var open = new CustomerOrder(new("co"), new("company"), new("rel"), new("n")).AddLine(new(new("a"), new("p"), new(1, new("kg"))));
        Assert.Equal(CommitSalesOrderCode.BusinessPrecondition, (await Make(open).ExecuteAsync(new("so"), new("v1"), "key", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.BusinessPrecondition, (await Make(new CustomerOrder(new("co"), new("company"), new("different"), new("n")).AddLine(new(new("a"), new("p"), new(1, new("kg")))).Accept(new("actor"), DateTimeOffset.UnixEpoch)).ExecuteAsync(new("so"), new("v1"), "key", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.Success, (await Make(Source()).ExecuteAsync(new("so"), new("v1"), "key", Ct)).Code);
    }    [Theory]
    [InlineData("company")] [InlineData("missing")] [InlineData("extra")] [InlineData("identity")]
    [InlineData("product")] [InlineData("quantity")] [InlineData("uom")]
    public async Task Rejects_inconsistent_authoritative_source(string variation)
    {
        var draft = Draft(); var tx = new Tx(draft);
        var source = new CustomerOrder(new("co"), new(variation == "company" ? "foreign" : "company"), new("rel"), new("n"))
            .AddLine(new(new(variation == "identity" ? "wrong" : "a"), new(variation == "product" ? "different" : "p"), new(variation == "quantity" ? 3 : 1, new(variation == "uom" ? "piece" : "kg"))));
        if (variation != "missing") source = source.AddLine(new(new("b"), new("p"), new(2, new("kg"))));
        if (variation == "extra") source = source.AddLine(new(new("c"), new("p"), new(3, new("kg"))));
        source = source.Accept(new("actor"), DateTimeOffset.UnixEpoch);
        var service = new CommitSalesOrder(new Access(), new Auth(true), new Parties(true), new Products(0), new Prereq(true), tx, TimeProvider.System, new Sources(source));
        Assert.Equal(CommitSalesOrderCode.BusinessPrecondition, (await service.ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
        Assert.Null(draft.Commitment);
    }
    [Fact] public async Task Missing_source_binding_fails_closed()
    {
        var service = new CommitSalesOrder(new Access(), new Auth(true), new Parties(true), new Products(0), new Prereq(true), new Tx(Draft()), TimeProvider.System, null);
        Assert.Equal(CommitSalesOrderCode.TechnicalFailure, (await service.ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
    }    [Fact] public async Task Equivalent_fresh_commit_is_accepted_but_changed_fact_is_unknown()
    {
        Assert.Equal(CommitSalesOrderCode.Success, (await Service(new Tx(Draft()) { Clone = true }).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
        Assert.Equal(CommitSalesOrderCode.UnknownOutcome, (await Service(new Tx(Draft()) { Corrupt = true }).ExecuteAsync(new("so"), new("v1"), "k", Ct)).Code);
    }    [Fact] public async Task In_progress_and_unknown_outcomes_do_not_invent_commitment()
    {
        var busy = new Tx(Draft()) { InProgress = true };
        var inProgress = await Service(busy).ExecuteAsync(new("so"), new("v1"), "key", Ct);
        Assert.Equal(CommitSalesOrderCode.InProgress, inProgress.Code); Assert.Null(inProgress.Order); Assert.Equal(0, busy.Calls);
        var unknown = await Service(new Tx(Draft()) { Throw = true }).ExecuteAsync(new("so"), new("v1"), "key", Ct);
        Assert.Equal(CommitSalesOrderCode.UnknownOutcome, unknown.Code); Assert.Null(unknown.Order);
    }    [Theory] [InlineData(true, false)] [InlineData(false, true)]
    public async Task Success_without_valid_owner_version_is_unknown(bool missing, bool blank)
    {
        var result = await Service(new Tx(Draft()) { MissingVersion = missing, BlankVersion = blank }).ExecuteAsync(new("so"), new("v1"), "k", Ct);
        Assert.Equal(CommitSalesOrderCode.UnknownOutcome, result.Code); Assert.Null(result.Order); Assert.Null(result.Version);
    }}
