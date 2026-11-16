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
using ProductEntity = Hamgam.Product.Domain.Product;

namespace Hamgam.G12HttpFixture;

// Deliberately controlled, non-normative test transaction and owner facts.
public sealed partial class FixtureOwner : IDerivedOrderAuthorizer, ICommitSalesOrderAuthorizer,
    ISalesCommitPrerequisites, ISalesDraftAuthorizer, ICustomerRelationshipStore, IProductStore,
    IDerivedOrderTransaction, ICommitSalesOrderTransaction, ISalesDraftMaintenanceTransaction, ICustomerOrderReader,
    ISalesCreateAuthorizer, ISalesOrderActionAuthorizer, ICustomerOrderAcceptancePrerequisites, ICustomerOrderStore,
    ICustomerOrderNumberIssuer, ICustomerOrderIdGenerator, ICustomerOrderMaintenanceTransaction, ICustomerOrderAcceptanceTransaction
{
    public string SalesVersion { get; private set; } = "sales-v1";
    private int draftVersion = 1;
    public string CustomerVersion { get; private set; } = "customer-v1";
    private int customerVersion = 1;
    private readonly Dictionary<CustomerOrder, string> customerVersions = new(ReferenceEqualityComparer.Instance);
    public string? VersionOf(CustomerOrder order) => customerVersions.TryGetValue(order, out var v) ? v : null;
    private readonly Dictionary<string, (string Request, CustomerOrderActionResult Result, string Version)> acceptances = new();
    public string? AcceptedOutcomeVersion(string key) => acceptances.TryGetValue(key, out var found) ? found.Version : null;
    public ValueTask<bool> CanCreateCustomerOrderAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(c.Company == Company);
    public ValueTask<bool> CanAcceptAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(c.Company == Company);
    public ValueTask<bool> IsSatisfiedAsync(IEffectiveContext c, CustomerOrder order, CancellationToken ct) => ValueTask.FromResult(c.Company == Company);
    public CustomerOrderId NewId() => new("co-1");
    public ValueTask<CustomerOrderBusinessNumber?> IssueAsync(CompanyId c, CancellationToken ct) => ValueTask.FromResult<CustomerOrderBusinessNumber?>(c == Company ? new("CO-1") : null);
    public async ValueTask<CreateOrderStoreResult> TryCreateAsync(CustomerOrder order, CancellationToken ct)
    {
        await gate.WaitAsync(ct); try { if (Customer is not null) return CreateOrderStoreResult.DuplicateId; Customer = order; CustomerVersion = "customer-v1"; customerVersions[order] = CustomerVersion; return CreateOrderStoreResult.Created; } finally { gate.Release(); }
    }
    public async ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId c, CustomerOrderId id, CustomerOrderVersion v, Func<CustomerOrder, CancellationToken, ValueTask<CustomerOrderActionResult>> change, CancellationToken ct)
    {
        await gate.WaitAsync(ct); try {
            if (c != Company || Customer is null || Customer.Id != id) return new(CustomerOrderActionCode.NotFound);
            if (v.OpaqueValue != CustomerVersion) return new(CustomerOrderActionCode.StaleConflict);
            var r = await change(Customer, ct); if (r.Code != CustomerOrderActionCode.Success) return r;
            Customer = r.Order; CustomerVersion = $"customer-v{++customerVersion}"; customerVersions[Customer!] = CustomerVersion; return r;
        } finally { gate.Release(); }
    }
    public async ValueTask<CustomerOrderActionResult> ExecuteAsync(CompanyId c, CustomerOrderId id, CustomerOrderVersion v, string key, Func<CustomerOrder, CancellationToken, ValueTask<CustomerOrderActionResult>> decide, CancellationToken ct)
    {
        await gate.WaitAsync(ct); try {
            var request = System.Text.Json.JsonSerializer.Serialize(new { c, id, v });
            if (acceptances.TryGetValue(key, out var old)) return old.Request == request ? old.Result with { Replayed = true } : new(CustomerOrderActionCode.IdempotencyConflict);
            if (c != Company || Customer is null || Customer.Id != id) return new(CustomerOrderActionCode.NotFound);
            if (v.OpaqueValue != CustomerVersion) return new(CustomerOrderActionCode.StaleConflict);
            var r = await decide(Customer, ct); if (r.Code != CustomerOrderActionCode.Success) return r;
            Customer = r.Order; CustomerVersion = $"customer-v{++customerVersion}"; customerVersions[Customer!] = CustomerVersion; acceptances.Add(key, (request, r, CustomerVersion)); return r;
        } finally { gate.Release(); }
    }
    private readonly Dictionary<string, (string Request, DerivedOrderResult Result)> derived = new();
    private readonly Dictionary<string, (string Request, CommitSalesOrderResult Result)> committed = new();
    public ValueTask<bool> CanDeriveAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(c.Company == Company);
    public ValueTask<bool> CanCommitAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(c.Company == Company);
    public ValueTask<bool> CanMaintainAsync(IEffectiveContext c, CancellationToken ct) => ValueTask.FromResult(c.Company == Company);
    public ValueTask<bool> IsSatisfiedAsync(IEffectiveContext c, SalesOrderDraft order, CancellationToken ct) => ValueTask.FromResult(c.Company == Company);
    public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) {
        if (c != Company || id.Value != "rel-1") return ValueTask.FromResult<CustomerRelationship?>(null);
        var relationship = new CustomerRelationship(id, new PartyReference.Person(new("fixture-person")), c);
        if (Environment.GetEnvironmentVariable("HAMGAM_FIXTURE_INACTIVE") == "1") relationship = relationship.Inactivate(new("fixture-actor"), TimeProvider.System);
        return ValueTask.FromResult<CustomerRelationship?>(relationship);
    }
    public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c, PartyReference p, CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c, CustomerRelationshipState? s, int limit, CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship r, CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<ProductEntity?> FindAsync(CompanyId c, ProductId id, CancellationToken ct) => ValueTask.FromResult<ProductEntity?>(c == Company && id.Value == "good-1" ? new(id, c, ProductKind.Good) : null);
    public ValueTask<bool> TryCreateAsync(ProductEntity p, CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<IReadOnlyList<ProductEntity>> ListAsync(CompanyId c, ProductId? id, int limit, CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<CustomerOrder?> FindByIdAsync(CompanyId c, CustomerOrderId id, CancellationToken ct) => ValueTask.FromResult<CustomerOrder?>(c == Company && Customer?.Id == id ? Customer : null);
    public ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId c, CustomerOrderBusinessNumber n, CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId c, CustomerOrderId? id, int limit, CancellationToken ct) => throw new NotSupportedException();

    public async ValueTask<DerivedOrderResult> ExecuteAsync(CompanyId c, ActorId a, CustomerOrderId id, CustomerOrderVersion v, string key, Func<CustomerOrder, DerivedOrderAllocation, CancellationToken, ValueTask<DerivedOrderResult>> decide, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try {
            var request = System.Text.Json.JsonSerializer.Serialize(new { c, a, id, v });
            if (key == "fixture-unknown") return new(DerivedOrderCode.UnknownOutcome);
            if (derived.TryGetValue(key, out var old)) return old.Request == request ? old.Result with { Replayed = true } : new(DerivedOrderCode.IdempotencyConflict);
            if (c != Company || Customer is null || id != Customer.Id) return new(DerivedOrderCode.NotFound);
            if (v.OpaqueValue != CustomerVersion) return new(DerivedOrderCode.StaleConflict);
            if (Sales is not null) return new(DerivedOrderCode.DuplicateSource);
            if (Customer.Lines.Count != 1 || Customer.Lines[0].Id.Value != "co-line") return new(DerivedOrderCode.BusinessPrecondition); // fixture supports a single mapped line
            var result = await decide(Customer, new(new("so-1"), new("SO-1"), new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("co-line")] = new("so-line") }), ct);
            if (result.Code != DerivedOrderCode.Success) return result;
            Sales = result.Order; SalesVersion = "draft-v1";
            result = result with { Version = new(SalesVersion) }; derived.Add(key, (request, result)); return result;
        } finally { gate.Release(); }
    }
    public async ValueTask<SalesOrderAccessResult> ExecuteAsync(CompanyId c, SalesOrderId id, SalesOrderVersion v, Func<SalesOrderDraft, SalesOrderAccessResult> change, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try {
            if (c != Company || Sales is null || Sales.Id != id) return new(SalesOrderAccessCode.NotFound);
            if (v.OpaqueValue != SalesVersion) return new(SalesOrderAccessCode.StaleConflict);
            var result = change(Sales); if (result.Code != SalesOrderAccessCode.Success) return result;
            Sales = result.Order; SalesVersion = $"draft-v{++draftVersion}"; return result with { Version = new(SalesVersion) };
        } finally { gate.Release(); }
    }
    public async ValueTask<CommitSalesOrderResult> ExecuteAsync(CompanyId c, ActorId a, SalesOrderId id, SalesOrderVersion v, string key, Func<SalesOrderDraft, CancellationToken, ValueTask<CommitSalesOrderResult>> decide, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try {
            var request = System.Text.Json.JsonSerializer.Serialize(new { c, a, id, v });
            if (committed.TryGetValue(key, out var old)) return old.Request == request ? old.Result with { Replayed = true } : new(CommitSalesOrderCode.IdempotencyConflict);
            if (c != Company || Sales is null || Sales.Id != id) return new(CommitSalesOrderCode.NotFound);
            if (v.OpaqueValue != SalesVersion) return new(CommitSalesOrderCode.StaleConflict);
            var result = await decide(Sales, ct); if (result.Code != CommitSalesOrderCode.Success) return result;
            Sales = result.Order; SalesVersion = "sales-v1";
            result = result with { Version = new(SalesVersion) }; committed.Add(key, (request, result)); return result;
        } finally { gate.Release(); }
    }
}
