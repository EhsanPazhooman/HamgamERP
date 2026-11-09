using System;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Sales.Contracts;

public sealed record CustomerOrderVersion(string OpaqueValue);
public sealed record RejectOrderRequest(CustomerOrderId Id, CustomerOrderVersion ExpectedVersion, string? Reason);
public enum RejectOrderOutcomeCode { Success, NotFound, BusinessPrecondition, StaleConflict, IdempotencyConflict, InProgress, UnknownOutcome, TechnicalFailure }
public sealed record RejectOrderOutcome(RejectOrderOutcomeCode Code, CustomerOrder? Order = null, bool Replayed = false);

// Candidate seam only: implementation must atomically scope and authorize the owner data,
// enforce the action's applicable prerequisites, compare version, validate Open state,
// record the immutable fact and outcome, and enforce scoped idempotency including replay.
// Unknown commit outcomes must not be reported as success or known failure.
public interface ICustomerOrderRejectionTransaction
{
    ValueTask<RejectOrderOutcome> ExecuteAsync(CompanyId company, ActorId actor, string idempotencyKey, RejectOrderRequest request, TimeProvider clock, CancellationToken ct);
}
