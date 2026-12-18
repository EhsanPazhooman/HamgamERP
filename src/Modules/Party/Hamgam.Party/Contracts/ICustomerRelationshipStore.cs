using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.Party.Contracts;

// Reads are company-scoped. Creation atomically enforces all-state pair and ID uniqueness.
// Listing orders by ID using ordinal comparison before applying the limit.
public interface ICustomerRelationshipStore
{
    ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId company, CustomerRelationshipId id, CancellationToken cancellationToken);
    ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId company, PartyReference party, CancellationToken cancellationToken);
    ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId company, CustomerRelationshipState? state, int limit, CancellationToken cancellationToken);
    ValueTask<IReadOnlyList<CustomerRelationship>> PageActiveAsync(CompanyId company, string name, CustomerRelationshipId? after, int limit, CancellationToken ct)
        => throw new System.NotSupportedException("Customer reference search is unavailable.");
    ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship relationship, CancellationToken cancellationToken);
}
public enum CreateRelationshipStoreResult { Created, DuplicatePair, DuplicateId }
public interface ICustomerRelationshipIdGenerator { CustomerRelationshipId NewId(); }
