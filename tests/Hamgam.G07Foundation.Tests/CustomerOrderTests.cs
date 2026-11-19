using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public sealed class CustomerOrderTests
{
    private static readonly CompanyId A = new("a"), B = new("b");
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(IEffectiveContext? context) : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult(context); }
    private sealed class Auth(bool allowed) : ISalesCreateAuthorizer { public ValueTask<bool> CanCreateCustomerOrderAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class Issuer : ICustomerOrderNumberIssuer { public string Number = "number"; public bool Fail; public int Calls; public ValueTask<CustomerOrderBusinessNumber?> IssueAsync(CompanyId c, CancellationToken ct) { Calls++; return Fail ? throw new InvalidOperationException() : ValueTask.FromResult<CustomerOrderBusinessNumber?>(new(Number)); } }
    private sealed class AtomicCandidate : IAtomicCustomerOrderCreator
    {
        public int Calls;
        public bool Pending;
        public bool Fail;
        public async Task<AtomicOrderCreateResult> CreateAsync(CompanyId company, CustomerOrderId id, CustomerRelationshipReference relationship,
            IReadOnlyList<CustomerOrderLine> lines, string key, Func<CancellationToken, Task<bool>> validate, CancellationToken ct = default)
        {
            Calls++;
            if (Fail) throw new InvalidOperationException("transaction failure");
            if (!await validate(ct)) return new(AtomicOrderCreateStatus.ReferenceUnavailable);
            if (Pending) return new(AtomicOrderCreateStatus.PendingCommit);
            var order = new CustomerOrder(id, company, relationship, new("CO-000001"));
            foreach (var line in lines) order = order.AddLine(line);
            return new(AtomicOrderCreateStatus.Created, order,new("original-version"));
        }
    }
    private sealed class Ids : ICustomerOrderIdGenerator { public string Id = "id"; public CustomerOrderId NewId() => new(Id); }
    private sealed class Orders : ICustomerOrderStore, ICustomerOrderReader
    {
        public readonly List<CustomerOrder> Rows = []; public bool Fail; public bool KnownFailure; public bool Cancel; public int Calls;
        public ValueTask<CreateOrderStoreResult> TryCreateAsync(CustomerOrder order, CancellationToken ct)
        {
            Calls++;
            if (Cancel) throw new OperationCanceledException(ct);
            if (Fail) throw new InvalidOperationException();
            if (KnownFailure) return ValueTask.FromResult(CreateOrderStoreResult.Failed);
            if (Rows.Any(x => x.Id == order.Id)) return ValueTask.FromResult(CreateOrderStoreResult.DuplicateId);
            if (Rows.Any(x => x.Company == order.Company && x.BusinessNumber == order.BusinessNumber)) return ValueTask.FromResult(CreateOrderStoreResult.DuplicateNumber);
            Rows.Add(order); return ValueTask.FromResult(CreateOrderStoreResult.Created);
        }
        public ValueTask<CustomerOrder?> FindByIdAsync(CompanyId c, CustomerOrderId id, CancellationToken ct) => ValueTask.FromResult(Rows.FirstOrDefault(x => x.Company == c && x.Id == id));
        public ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId c, CustomerOrderBusinessNumber n, CancellationToken ct) => ValueTask.FromResult(Rows.FirstOrDefault(x => x.Company == c && x.BusinessNumber == n));
        public ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId c, CustomerOrderId? after, int limit, CancellationToken ct) => ValueTask.FromResult<IReadOnlyList<CustomerOrder>>(Rows.Where(x => x.Company == c && (after is null || StringComparer.Ordinal.Compare(x.Id.Value, after.Value) > 0)).OrderBy(x => x.Id.Value, StringComparer.Ordinal).Take(limit).ToArray());
    }
    private sealed class ReadAuth : ISalesReadAuthorizer { public ValueTask<bool> CanReadCustomerOrdersAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class Relationships : ICustomerRelationshipStore
    {
        public CustomerRelationship? Result;
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) => ValueTask.FromResult(Result);
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c, PartyReference p, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c, CustomerRelationshipState? s, int l, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship r, CancellationToken ct) => throw new NotSupportedException();
    }
    private sealed class Fixture
    {
        public readonly Orders Store = new(); public readonly Relationships Relationships = new(); public readonly Issuer Issuer = new(); public readonly Ids Ids = new();
        public Fixture() { Relationships.Result = Relationship(A, false); }
        public CreateEmptyCustomerOrder Service(IEffectiveContextAccessor? context = null, ISalesCreateAuthorizer? auth = null) => new(context ?? new Access(new Context(new("actor"), A)), auth ?? new Auth(true), Relationships, Issuer, Ids, Store);
    }
    private static CustomerRelationship Relationship(CompanyId company, bool inactive)
    {
        var r = new CustomerRelationship(new("relationship"), new PartyReference.Person(new("person")), company);
        return inactive ? r.Inactivate(new("actor"), TimeProvider.System) : r;
    }
    [Fact] public async Task Atomic_create_uses_owner_validation_and_does_not_call_the_separate_issuer()
    {
        var f = new Fixture(); var atomic = new AtomicCandidate();
        var result = await f.Service().ExecuteAtomicAsync(new("relationship"), [], "request-key", atomic, TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.Success, result.Code); Assert.Equal("CO-000001", result.Order!.BusinessNumber.Value);
        Assert.Equal(1, atomic.Calls); Assert.Equal(0, f.Issuer.Calls); Assert.Empty(f.Store.Rows);
        f.Relationships.Result = null;
        var failed = await f.Service().ExecuteAtomicAsync(new("relationship"), [], "another-key", atomic, TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.RelationshipNotFound, failed.Code);
    }
    [Fact] public async Task Atomic_create_does_not_require_the_non_atomic_writer_or_issuer()
    {
        var f=new Fixture(); var atomic=new AtomicCandidate();
        var service=new CreateEmptyCustomerOrder(new Access(new Context(new("actor"),A)),new Auth(true),f.Relationships,null,f.Ids,null);
        Assert.Equal(CreateCustomerOrderCode.Success,(await service.ExecuteAtomicAsync(new("relationship"),[],"key",atomic,TestContext.Current.CancellationToken)).Code);
        Assert.Equal(CreateCustomerOrderCode.TechnicalFailure,(await service.ExecuteAsync(new("relationship"),TestContext.Current.CancellationToken)).Code);
    }
    [Fact] public async Task Atomic_create_does_not_report_success_before_caller_commit()
    {
        var f = new Fixture(); var atomic = new AtomicCandidate { Pending = true };
        var result = await f.Service().ExecuteAtomicAsync(new("relationship"), [], "request-key", atomic, TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.PersistenceOutcomeUnknown, result.Code); Assert.Null(result.Order);
    }
    [Fact] public async Task Internal_order_transaction_failure_never_reports_success()
    {
        var f = new Fixture(); var writer = new AtomicCandidate { Fail = true };
        var workflow = new InternalCreationWorkflow(null!, f.Service(), writer);
        var result = await workflow.CreateEmptyOrderAsync(new("relationship"), "key", true, TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.PersistenceOutcomeUnknown, result.Code); Assert.Null(result.Order);
    }
    [Fact] public async Task Internal_composition_requires_confirmation_and_application_authorization()
    {
        var f = new Fixture(); var writer = new AtomicCandidate();
        var workflow = new InternalCreationWorkflow(null!, f.Service(), writer);
        Assert.Throws<InvalidOperationException>(() => { _ = workflow.CreateEmptyOrderAsync(new("relationship"), "key", false, TestContext.Current.CancellationToken); });
        Assert.Equal(0, writer.Calls);
        var denied = new InternalCreationWorkflow(null!, f.Service(auth: new Auth(false)), writer);
        Assert.Equal(CreateCustomerOrderCode.Unauthorized, (await denied.CreateEmptyOrderAsync(new("relationship"), "key", true, TestContext.Current.CancellationToken)).Code);
        Assert.Equal(0, writer.Calls);
        var success = await workflow.CreateEmptyOrderAsync(new("relationship"), "key", true, TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.Success, success.Code); Assert.Equal(1, writer.Calls);
    }
    [Theory]
    [InlineData(false)] [InlineData(true)]
    public async Task Active_and_inactive_relationships_create_empty_open_order(bool inactive)
    {
        var f = new Fixture(); f.Relationships.Result = Relationship(A, inactive);
        var result = await f.Service().ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.Success, result.Code); var order = Assert.Single(f.Store.Rows);
        Assert.Same(order, result.Order); Assert.Equal(CustomerOrderState.Open, order.State); Assert.Equal(A, order.Company);
        Assert.Equal("relationship", order.Relationship.Value); Assert.Equal("id", order.Id.Value); Assert.Equal("number", order.BusinessNumber.Value);
        Assert.NotEqual((object)order.Id, order.BusinessNumber);
        Assert.Empty(order.Lines);
        Assert.Null(typeof(CustomerOrder).GetProperty("Commitment")); Assert.Null(typeof(CustomerOrder).GetProperty("SalesOrder"));
        Assert.Null(typeof(CustomerOrder).GetProperty("Company")!.SetMethod);
    }
    [Fact] public async Task Missing_and_cross_company_relationships_are_rejected()
    {
        var f = new Fixture(); f.Relationships.Result = null;
        Assert.Equal(CreateCustomerOrderCode.RelationshipNotFound, (await f.Service().ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken)).Code);
        f.Relationships.Result = Relationship(B, false);
        Assert.Equal(CreateCustomerOrderCode.RelationshipNotFound, (await f.Service().ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken)).Code); Assert.Empty(f.Store.Rows);
    }
    [Fact] public async Task Context_and_authorization_fail_closed()
    {
        var f = new Fixture();
        Assert.Equal(CreateCustomerOrderCode.ContextUnavailable, (await f.Service(new Access(null)).ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken)).Code);
        Assert.Equal(CreateCustomerOrderCode.Unauthorized, (await f.Service(auth: new Auth(false)).ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken)).Code);
        Assert.Empty(f.Store.Rows);
    }
    [Fact] public async Task Duplicate_number_and_identity_are_distinguished()
    {
        var f = new Fixture(); var service = f.Service();
        Assert.Equal(CreateCustomerOrderCode.Success, (await service.ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken)).Code);
        f.Ids.Id = "other";
        Assert.Equal(CreateCustomerOrderCode.DuplicateNumber, (await service.ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken)).Code);
        f.Ids.Id = "id"; f.Issuer.Number = "other-number";
        Assert.Equal(CreateCustomerOrderCode.IdentityConflict, (await service.ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken)).Code);
        Assert.Single(f.Store.Rows);
    }
    [Fact] public async Task Issuer_and_store_failures_do_not_report_success()
    {
        var f = new Fixture(); f.Issuer.Fail = true;
        Assert.Equal(CreateCustomerOrderCode.NumberIssuanceFailed, (await f.Service().ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken)).Code);
        f.Issuer.Fail = false; f.Store.Fail = true;
        Assert.Equal(CreateCustomerOrderCode.PersistenceOutcomeUnknown, (await f.Service().ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken)).Code); Assert.Empty(f.Store.Rows);
    }
    [Fact] public async Task Denied_requests_do_not_issue_numbers_or_write()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        await f.Service(new Access(null)).ExecuteAsync(new("relationship"), ct);
        await f.Service(auth: new Auth(false)).ExecuteAsync(new("relationship"), ct);
        f.Relationships.Result = Relationship(B, false);
        await f.Service().ExecuteAsync(new("relationship"), ct);
        Assert.Equal(0, f.Issuer.Calls); Assert.Equal(0, f.Store.Calls); Assert.Empty(f.Store.Rows);
    }
    [Fact] public async Task Incorrect_returned_relationship_identity_is_rejected_before_issuance()
    {
        var f = new Fixture();
        var result = await f.Service().ExecuteAsync(new("other"), TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.RelationshipNotFound, result.Code); Assert.Null(result.Order);
        Assert.Equal(0, f.Issuer.Calls); Assert.Equal(0, f.Store.Calls);
    }
    [Fact] public async Task Known_persistence_failure_and_unknown_outcome_are_distinct()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        f.Store.KnownFailure = true;
        var known = await f.Service().ExecuteAsync(new("relationship"), ct);
        Assert.Equal(CreateCustomerOrderCode.PersistenceFailed, known.Code); Assert.Null(known.Order);
        f.Store.KnownFailure = false; f.Store.Fail = true;
        var unknown = await f.Service().ExecuteAsync(new("relationship"), ct);
        Assert.Equal(CreateCustomerOrderCode.PersistenceOutcomeUnknown, unknown.Code); Assert.Null(unknown.Order);
    }
    [Fact] public async Task Cancellation_from_store_is_propagated()
    {
        var f = new Fixture(); f.Store.Cancel = true;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await f.Service().ExecuteAsync(new("relationship"), TestContext.Current.CancellationToken));
    }
    [Fact] public async Task Same_number_is_allowed_in_distinct_company_scopes()
    {
        var f = new Fixture(); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(CreateCustomerOrderCode.Success, (await f.Service().ExecuteAsync(new("relationship"), ct)).Code);
        f.Ids.Id = "second"; f.Relationships.Result = Relationship(B, false);
        var result = await f.Service(new Access(new Context(new("actor"), B))).ExecuteAsync(new("relationship"), ct);
        Assert.Equal(CreateCustomerOrderCode.Success, result.Code); Assert.Equal(B, result.Order!.Company); Assert.Equal(2, f.Store.Rows.Count);
    }
    [Fact] public async Task Captured_order_remains_readable_without_party_lookup()
    {
        var f = new Fixture(); f.Relationships.Result = Relationship(A, true); var ct = TestContext.Current.CancellationToken;
        var created = await f.Service().ExecuteAsync(new("relationship"), ct); Assert.Equal(CreateCustomerOrderCode.Success, created.Code);
        f.Relationships.Result = null;
        var reader = new ReadCustomerOrders(new Access(new Context(new("actor"), A)), new ReadAuth(), f.Store);
        var read = await reader.ByIdAsync(created.Order!.Id, ct);
        Assert.Equal(CustomerOrderReadCode.Success, read.Code); Assert.Equal("relationship", read.Value!.Relationship.Value); Assert.Equal(1, f.Issuer.Calls); Assert.Single(f.Store.Rows);
    }
    [Fact] public async Task Order_captured_with_inactive_relationship_can_be_rejected_without_issuing_another_number()
    {
        var f = new Fixture(); f.Relationships.Result = Relationship(A, true); var ct = TestContext.Current.CancellationToken;
        var created = await f.Service().ExecuteAsync(new("relationship"), ct);
        Assert.Equal(CreateCustomerOrderCode.Success, created.Code);
        f.Relationships.Result = null;
        var rejected = created.Order!.Reject(new("actor"), DateTimeOffset.UnixEpoch);
        Assert.Equal(CustomerOrderState.Rejected, rejected.State); Assert.Null(rejected.Rejection!.Reason);
        Assert.Equal(1, f.Issuer.Calls); Assert.Single(f.Store.Rows);
    }
}
