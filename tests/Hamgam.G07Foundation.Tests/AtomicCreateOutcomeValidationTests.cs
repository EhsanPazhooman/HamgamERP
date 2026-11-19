using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public sealed class AtomicCreateOutcomeValidationTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor
    { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), new("company"))); }
    private sealed class Authorization : ISalesCreateAuthorizer
    { public ValueTask<bool> CanCreateCustomerOrderAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(true); }
    private sealed class Ids : ICustomerOrderIdGenerator { public CustomerOrderId NewId() => new("new-id"); }
    private sealed class Issuer : ICustomerOrderNumberIssuer
    { public ValueTask<CustomerOrderBusinessNumber?> IssueAsync(CompanyId company, CancellationToken ct) => throw new InvalidOperationException(); }
    private sealed class Orders : ICustomerOrderStore
    { public ValueTask<CreateOrderStoreResult> TryCreateAsync(CustomerOrder order, CancellationToken ct) => throw new InvalidOperationException(); }
    private sealed class Relationships : ICustomerRelationshipStore
    {
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) => ValueTask.FromResult<CustomerRelationship?>(new(id, new PartyReference.Person(new("person")), c));
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c, PartyReference p, CancellationToken ct) => throw new InvalidOperationException();
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c, CustomerRelationshipState? s, int limit, CancellationToken ct) => throw new InvalidOperationException();
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship relationship, CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class Creator(AtomicOrderCreateStatus status, CustomerOrder? order, bool validate, bool missingVersion=false) : IAtomicCustomerOrderCreator
    {
        public async Task<AtomicOrderCreateResult> CreateAsync(CompanyId company, CustomerOrderId id, CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key, Func<CancellationToken, Task<bool>> validateOwnerReferences, CancellationToken ct = default)
        {
            if (validate) await validateOwnerReferences(ct);
            return new(status, order,order is null || missingVersion ? null : new("original-version"));
        }
    }
    private static CustomerOrder Order(string id = "new-id", string company = "company", string relationship = "relationship", string number = "CO-000001") => new(new(id), new(company), new(relationship), new(number));
    private static CreateEmptyCustomerOrder Service() => new(new Access(), new Authorization(), new Relationships(), new Issuer(), new Ids(), new Orders());

    [Fact] public async Task CreatedRequiresOwnerValidationAndExactCreationResult()
    {
        var service = Service();
        foreach (var creator in new[] {
            new Creator(AtomicOrderCreateStatus.Created, Order(), false),
            new Creator(AtomicOrderCreateStatus.Created, null, true),
            new Creator(AtomicOrderCreateStatus.Created, Order(id: "wrong"), true),
            new Creator(AtomicOrderCreateStatus.Created, Order(company: "other"), true),
            new Creator(AtomicOrderCreateStatus.Created, Order(relationship: "other"), true),
            new Creator(AtomicOrderCreateStatus.Created, Order(number: "invalid"), true),
            new Creator(AtomicOrderCreateStatus.Created, Order(number: "co-1"), true),
            new Creator(AtomicOrderCreateStatus.Created, Order().Reject(new("actor"), DateTimeOffset.UnixEpoch), true) })
        {
            var result = await service.ExecuteAtomicAsync(new("relationship"), [], "key", creator, TestContext.Current.CancellationToken);
            Assert.Equal(CreateCustomerOrderCode.PersistenceOutcomeUnknown, result.Code); Assert.Null(result.Order);
        }
    }

    [Fact] public async Task ReplayMayReturnOriginalIdWithoutRepeatingValidation()
    {
        var result = await Service().ExecuteAtomicAsync(new("relationship"), [], "key", new Creator(AtomicOrderCreateStatus.Replayed, Order(id: "original"), false), TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.Success, result.Code); Assert.Equal("original", result.Order!.Id.Value);
        Assert.Equal("original-version",result.Version!.OpaqueValue);
    }
    [Fact] public async Task ReplayWithoutOriginalVersionIsUnknownRatherThanANewCurrentVersion()
    {
        var result=await Service().ExecuteAtomicAsync(new("relationship"),[],"key",new Creator(AtomicOrderCreateStatus.Replayed,Order(id:"original"),false,missingVersion:true),TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.PersistenceOutcomeUnknown,result.Code); Assert.Null(result.Version);
    }

    [Theory]
    [InlineData(AtomicOrderCreateStatus.RecoveryUnavailable)]
    [InlineData((AtomicOrderCreateStatus)999)]
    public async Task UnrecognizedOrUnavailableOutcomeIsNotMisreportedAsMissingRelationship(AtomicOrderCreateStatus status)
    {
        var result = await Service().ExecuteAtomicAsync(new("relationship"), [], "key", new Creator(status, null, false), TestContext.Current.CancellationToken);
        Assert.Equal(CreateCustomerOrderCode.PersistenceOutcomeUnknown, result.Code);
    }
}
