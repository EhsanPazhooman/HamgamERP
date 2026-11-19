using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;

namespace Hamgam.Application.Fulfillment;

public enum CancelFulfillmentCode { Success, InvalidInput, ContextUnavailable, Unauthorized, NotFound, BusinessPrecondition, StaleConflict, IdempotencyConflict, InProgress, TechnicalFailure, UnknownOutcome }
public sealed record CancelFulfillmentResult(CancelFulfillmentCode Code, PlannedFulfillment? Fulfillment = null, FulfillmentVersion? Version = null, bool Replayed = false);
public interface ICancelFulfillmentAuthorizer { ValueTask<bool> CanCancelAsync(IEffectiveContext context, CancellationToken ct); }

// Evidence is supplied by the Inventory owner inside the coordinating transaction. Null means
// unavailable; two empty collections mean Inventory has authoritatively confirmed no reservations.
public sealed record CancellationReservation(string Id, Quantity Remaining);
public sealed record CancellationInventoryEvidence(IReadOnlyList<CancellationReservation> Active, IReadOnlyList<CancellationReservation> Released);

// The owner must check the expected version and source lifecycle, obtain current Inventory facts,
// and atomically commit cancellation, all reservation releases, capacity removal, version and
// recorded outcome. Scoped replay/conflict and unknown-outcome recovery remain binding obligations.
public interface ICancelFulfillmentTransaction
{
    ValueTask<CancelFulfillmentResult> ExecuteAsync(CompanyId company, ActorId actor, FulfillmentId id,
        FulfillmentVersion expectedVersion, string key, string reason,
        Func<PlannedFulfillment, bool, CancellationInventoryEvidence?, CancellationToken, ValueTask<CancelFulfillmentResult>> decide,
        CancellationToken ct);
}

public sealed class CancelPlannedFulfillment(IEffectiveContextAccessor? contexts, ICancelFulfillmentAuthorizer? authorizer,
    ICancelFulfillmentTransaction? transaction, TimeProvider? clock)
{
    public async ValueTask<CancelFulfillmentResult> ExecuteAsync(FulfillmentId? id, FulfillmentVersion? version, string? key, string? reason, CancellationToken ct = default)
    {
        if (contexts is null) return new(CancelFulfillmentCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Company is null || context.Actor is null) return new(CancelFulfillmentCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanCancelAsync(context, ct)) return new(CancelFulfillmentCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(CancelFulfillmentCode.TechnicalFailure); }
        if (id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(reason)) return new(CancelFulfillmentCode.InvalidInput);
        if (transaction is null || clock is null) return new(CancelFulfillmentCode.TechnicalFailure);
        try
        {
            PlannedFulfillment? expected = null;
            var result = await transaction.ExecuteAsync(context.Company, context.Actor, id, version, key, reason, (order, plannedWithoutDeparture, inventory, token) =>
            {
                token.ThrowIfCancellationRequested();
                if (order is null || order.Id != id || order.Company != context.Company) return ValueTask.FromResult(new CancelFulfillmentResult(CancelFulfillmentCode.NotFound));
                if (!plannedWithoutDeparture || order.Cancellation is not null) return ValueTask.FromResult(new CancelFulfillmentResult(CancelFulfillmentCode.BusinessPrecondition));
                if (inventory?.Active is null || inventory.Released is null) return ValueTask.FromResult(new CancelFulfillmentResult(CancelFulfillmentCode.TechnicalFailure));
                var active = inventory.Active.ToArray(); var released = inventory.Released.ToArray();
                if (active.Any(x => x is null || string.IsNullOrWhiteSpace(x.Id) || x.Remaining is null || x.Remaining.Amount <= 0) ||
                    released.Any(x => x is null || string.IsNullOrWhiteSpace(x.Id) || x.Remaining is null || x.Remaining.Amount <= 0) ||
                    active.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != active.Length ||
                    released.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != released.Length ||
                    active.Length != released.Length || active.Any(x => !released.Contains(x)))
                    return ValueTask.FromResult(new CancelFulfillmentResult(CancelFulfillmentCode.BusinessPrecondition));
                expected = order.Cancel(context.Actor, clock.GetUtcNow(), reason);
                return ValueTask.FromResult(new CancelFulfillmentResult(CancelFulfillmentCode.Success, expected));
            }, ct);
            if (result is null) return new(CancelFulfillmentCode.UnknownOutcome);
            if (result.Code != CancelFulfillmentCode.Success) return new(result.Code);
            var actual = result.Fulfillment;
            if (actual is null || actual.Id != id || actual.Company != context.Company || actual.Cancellation is null || actual.Cancellation.Reason != reason ||
                result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue)) return new(CancelFulfillmentCode.UnknownOutcome);
            if (!result.Replayed && (expected is null || actual.BusinessNumber != expected.BusinessNumber || actual.SalesOrderId != expected.SalesOrderId ||
                actual.WarehouseId != expected.WarehouseId || actual.Cancellation != expected.Cancellation || !actual.Lines.SequenceEqual(expected.Lines) || !actual.WarehouseHistory.SequenceEqual(expected.WarehouseHistory) || !Equals(actual.Destination,expected.Destination) || !actual.DestinationHistory.SequenceEqual(expected.DestinationHistory)))
                return new(CancelFulfillmentCode.UnknownOutcome);
            if (result.Replayed && expected is not null) return new(CancelFulfillmentCode.UnknownOutcome);
            return result;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(CancelFulfillmentCode.UnknownOutcome); }
    }
}
