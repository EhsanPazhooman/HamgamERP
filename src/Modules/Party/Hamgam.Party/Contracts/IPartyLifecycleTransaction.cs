using System;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.Party.Contracts;

// Opaque to application consumers; an adapter owns equality and token generation.
public sealed record RelationshipVersion(string OpaqueValue);
public sealed record VersionedRelationship(CustomerRelationship Relationship, RelationshipVersion Version);
public sealed record LifecycleRequest(CustomerRelationshipId Id, CustomerRelationshipState Target, RelationshipVersion ExpectedVersion);
public enum LifecycleOutcomeCode { Success, NotFound, BusinessPrecondition, BusinessRuleViolation, StaleConflict, IdempotencyConflict, InProgress, Contention, UnknownOutcome, TechnicalFailure }
public sealed record LifecycleOutcome(LifecycleOutcomeCode Code, VersionedRelationship? Result = null, bool Replayed = false);

// Implementations must atomically check scoped idempotency, compare version and state,
// append the fact and record the original outcome in one transaction. Failed or
// uncertain persistence must never be reported as a successful commit.
public interface IPartyLifecycleTransaction
{
    ValueTask<LifecycleOutcome> ExecuteAsync(CompanyId company, ActorId actor, string key, LifecycleRequest request, TimeProvider clock, CancellationToken cancellationToken);
    ValueTask<LifecycleOutcome> RecoverAsync(CompanyId company, ActorId actor, string key, LifecycleRequest request, CancellationToken cancellationToken);
    ValueTask<VersionedRelationship?> ReadAsync(CompanyId company, CustomerRelationshipId id, CancellationToken cancellationToken);
}
