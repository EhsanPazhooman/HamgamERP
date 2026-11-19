using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Party.Domain;
using Hamgam.Sales.Contracts;

// Composition only. Security, Company and authoritative Party providers must be
// supplied by the deployment; this type does not construct or trust identities.
public sealed class InternalCreationWorkflow(PartyApplicationService party, CreateEmptyCustomerOrder orders,
    IAtomicCustomerOrderCreator writer)
{
    public ValueTask<PartyResult<RelationshipView>> CreateRelationshipAsync(PartyReference reference, bool confirmed, CancellationToken ct = default)
    {
        if (!confirmed) throw new InvalidOperationException("Explicit confirmation is required.");
        ArgumentNullException.ThrowIfNull(reference);
        return party.CreateAsync(reference, ct);
    }

    public ValueTask<CreateCustomerOrderResult> CreateEmptyOrderAsync(CustomerRelationshipId relationship, string key,
        bool confirmed, CancellationToken ct = default)
    {
        if (!confirmed) throw new InvalidOperationException("Explicit confirmation is required.");
        ArgumentNullException.ThrowIfNull(relationship);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return orders.ExecuteAtomicAsync(relationship, [], key, writer, ct);
    }
}
