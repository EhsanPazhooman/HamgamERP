using System;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Sales;

public interface ISalesRejectAuthorizer { ValueTask<bool> CanRejectAsync(IEffectiveContext context, CancellationToken ct); }
public enum RejectCustomerOrderCode { Success, ContextUnavailable, Unauthorized, InvalidInput, NotFound, BusinessPrecondition, StaleConflict, IdempotencyConflict, InProgress, UnknownOutcome, TechnicalFailure }
public sealed record RejectCustomerOrderResult(RejectCustomerOrderCode Code, CustomerOrder? Order = null, bool Replayed = false);

// No production transaction or security binding is supplied.
public sealed class RejectCustomerOrder(IEffectiveContextAccessor? contexts, ISalesRejectAuthorizer? authorizer, ICustomerOrderRejectionTransaction transaction, TimeProvider clock)
{
    public async ValueTask<RejectCustomerOrderResult> ExecuteAsync(CustomerOrderId? id, CustomerOrderVersion? version, string? key, string? reason, CancellationToken ct = default)
    {
        var context = contexts is null ? null : await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null) return new(RejectCustomerOrderCode.ContextUnavailable);
        if (authorizer is null || !await authorizer.CanRejectAsync(context, ct)) return new(RejectCustomerOrderCode.Unauthorized);
        if (id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key)) return new(RejectCustomerOrderCode.InvalidInput);
        try
        {
            var outcome = await transaction.ExecuteAsync(context.Company, context.Actor, key, new(id, version, reason), clock, ct);
            if (outcome.Code == RejectOrderOutcomeCode.Success && (outcome.Order is null || outcome.Order.Company != context.Company || outcome.Order.Id != id || outcome.Order.State != CustomerOrderState.Rejected || outcome.Order.Rejection is null || outcome.Order.Rejection.Actor != context.Actor || !string.Equals(outcome.Order.Rejection.Reason, reason, StringComparison.Ordinal))) return new(RejectCustomerOrderCode.UnknownOutcome);
            return outcome.Code switch
            {
                RejectOrderOutcomeCode.Success => new(RejectCustomerOrderCode.Success, outcome.Order, outcome.Replayed),
                RejectOrderOutcomeCode.NotFound => new(RejectCustomerOrderCode.NotFound),
                RejectOrderOutcomeCode.BusinessPrecondition => new(RejectCustomerOrderCode.BusinessPrecondition),
                RejectOrderOutcomeCode.StaleConflict => new(RejectCustomerOrderCode.StaleConflict),
                RejectOrderOutcomeCode.IdempotencyConflict => new(RejectCustomerOrderCode.IdempotencyConflict),
                RejectOrderOutcomeCode.InProgress => new(RejectCustomerOrderCode.InProgress),
                RejectOrderOutcomeCode.UnknownOutcome => new(RejectCustomerOrderCode.UnknownOutcome),
                RejectOrderOutcomeCode.TechnicalFailure => new(RejectCustomerOrderCode.TechnicalFailure),
                _ => new(RejectCustomerOrderCode.UnknownOutcome)
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(RejectCustomerOrderCode.UnknownOutcome); }
    }
}
