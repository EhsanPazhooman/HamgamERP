using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Xunit;

public sealed class InternalCreationWorkflowTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(IEffectiveContext? value) : IEffectiveContextAccessor
    { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult(value); }
    private sealed class Authorization(bool allowed) : IPartyOperationAuthorizer
    { public ValueTask<bool> IsAllowedAsync(IEffectiveContext context, PartyOperation op, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class References(bool available) : IPartyReferenceReader
    { public ValueTask<bool> IsAccessibleAsync(PartyReference party, CompanyId company, CancellationToken ct) => ValueTask.FromResult(available); }
    private sealed class Ids : ICustomerRelationshipIdGenerator { public CustomerRelationshipId NewId() => new("generated"); }
    private sealed class Store : ICustomerRelationshipStore
    {
        public int Writes;
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId company, CustomerRelationshipId id, CancellationToken ct) => ValueTask.FromResult<CustomerRelationship?>(null);
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId company, PartyReference party, CancellationToken ct) => ValueTask.FromResult<CustomerRelationship?>(null);
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId company, CustomerRelationshipState? state, int limit, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship relationship, CancellationToken ct) { Writes++; return ValueTask.FromResult(CreateRelationshipStoreResult.Created); }
    }

    [Theory]
    [InlineData(false, true, PartyResultCode.Forbidden, 0)]
    [InlineData(true, false, PartyResultCode.NotFound, 0)]
    [InlineData(true, true, PartyResultCode.Success, 1)]
    public async Task Relationship_composition_requires_authority_and_owner_reference(bool allowed, bool available, PartyResultCode expected, int writes)
    {
        var store = new Store();
        var service = new PartyApplicationService(new Access(new Context(new("actor"), new("company"))), new Authorization(allowed), new References(available), store, new Ids());
        var workflow = new InternalCreationWorkflow(service, null!, null!);
        var result = await workflow.CreateRelationshipAsync(new PartyReference.Person(new("person")), true, TestContext.Current.CancellationToken);
        Assert.Equal(expected, result.Code); Assert.Equal(writes, store.Writes);
    }

    [Fact]
    public void Relationship_creation_without_explicit_confirmation_does_not_call_service()
    {
        var workflow = new InternalCreationWorkflow(null!, null!, null!);
        Assert.Throws<InvalidOperationException>(() => { _ = workflow.CreateRelationshipAsync(new PartyReference.Person(new("person")), false, TestContext.Current.CancellationToken); });
    }
}
