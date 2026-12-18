using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Domain;

namespace Hamgam.Application.Inventory;

public enum DepartureCode { Success, InvalidInput, ContextUnavailable, Unauthorized, NotFound, BusinessPrecondition, StaleConflict, IdempotencyConflict, InProgress, TechnicalFailure, UnknownOutcome, NotApplied, DestinationUnavailable, InsufficientStock, ReservationConflict, InvalidFulfillmentState, InvalidOccurrence, OverDeparture, WarehouseMismatch }
public enum ReservationPolicy { Required, Optional }
public sealed record AvailableReservation(string Id, Quantity Remaining);
public sealed record DepartureOwnerFacts(CompanyId Company, FulfillmentId Fulfillment, FulfillmentLineId Line, string GoodId,
    string WarehouseId, bool Executable, Quantity Allocated, Quantity Departed, Quantity OnHand,
    ReservationPolicy? Policy, IReadOnlyList<AvailableReservation>? Reservations, StockDepartureId NewId, bool? DestinationReady = null, string? OwnerVersion = null,
    string? SalesOrderId = null, string? SalesOrderLineId = null);
public sealed record DepartureResult(DepartureCode Code, StockDeparture? Departure = null, FulfillmentVersion? Version = null, bool InProgress = false, bool Replayed = false);
public interface IDepartureAuthorizer { ValueTask<bool> CanDepartAsync(IEffectiveContext context, CancellationToken ct); }
public interface IStockDepartureHistoryAuthorizer { ValueTask<bool> CanReadAsync(IEffectiveContext context,CancellationToken ct); }
// Attests the current stored complete snapshot, not a caller-provided destination flag.
public interface IFulfillmentDestinationAuthority { ValueTask<bool?> HasCompleteSnapshotAsync(CompanyId company, FulfillmentId fulfillment, CancellationToken ct); }
// Completeness is established by the destination owner; opaque byte presence alone
// is not evidence that the captured business address is complete.
public interface IFulfillmentDestinationCompleteness
{
    ValueTask<bool?> IsCompleteAsync(FulfillmentDestination destination,CancellationToken ct);
}
public sealed class StoredFulfillmentDestinationAuthority(IFulfillmentPlanReader reader,IFulfillmentDestinationCompleteness? completeness) : IFulfillmentDestinationAuthority
{
    public async ValueTask<bool?> HasCompleteSnapshotAsync(CompanyId company,FulfillmentId fulfillment,CancellationToken ct)
    {
        var result=await reader.FindAsync(company,fulfillment,ct);
        if(result.Code!=PlanFulfillmentCode.Success || result.Fulfillment is null || result.Fulfillment.Company!=company || result.Fulfillment.Id!=fulfillment || result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue)) return null;
        var destination=result.Fulfillment.Destination;
        if(destination is null) return false;
        return completeness is null ? null : await completeness.IsCompleteAsync(destination,ct);
    }
}
// Owner supplies the current same-company Good and Warehouse, and only reservations belonging
// to this Fulfillment line and Warehouse. It revalidates facts/version inside its consistency boundary and atomically records
// departure, stock deduction, reservation consumption, lifecycle and idempotency outcome.
// Implementations must replay the original outcome or return conflict/in-progress/unknown.
public interface IStockDepartureTransaction
{
    ValueTask<DepartureResult> ExecuteAsync(CompanyId company, ActorId actor, FulfillmentId fulfillment, FulfillmentLineId line,
        FulfillmentVersion version, string key, string warehouse, Quantity quantity, DateTimeOffset occurrence,
        IReadOnlyList<ReservationConsumption> mapping,
        Func<DepartureOwnerFacts, CancellationToken, ValueTask<DepartureResult>> decide, CancellationToken ct);
}
public sealed class RecordStockDeparture(IEffectiveContextAccessor? contexts, IDepartureAuthorizer? authorizer,
    IFulfillmentDestinationAuthority? destination, IStockDepartureTransaction? transaction, TimeProvider? clock = null)
{
    public async ValueTask<DepartureResult> ExecuteAsync(FulfillmentId? fulfillment, FulfillmentLineId? line, FulfillmentVersion? version,
        string? key, string? warehouse, Quantity? quantity, DateTimeOffset occurrence, IReadOnlyList<ReservationConsumption>? mapping, CancellationToken ct = default)
    {
        if (contexts is null) return new(DepartureCode.ContextUnavailable);
        IEffectiveContext? context;
        try { context = await contexts.GetAsync(ct); if (context?.Company is null || context.Actor is null) return new(DepartureCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanDepartAsync(context, ct)) return new(DepartureCode.Unauthorized); }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(DepartureCode.TechnicalFailure); }
        if (fulfillment is null || line is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key) || key.Length > 200 ||
            string.IsNullOrWhiteSpace(warehouse) || quantity is null || quantity.Amount <= 0 || occurrence==default || mapping is null) return new(DepartureCode.InvalidInput);
        if (destination is null || transaction is null) return new(DepartureCode.TechnicalFailure);
        var requested = mapping.ToArray();
        try
        {
            StockDeparture? expected = null; var invocations = 0;
            var result = await transaction.ExecuteAsync(context.Company, context.Actor, fulfillment, line, version, key, warehouse, quantity, occurrence, requested, (facts, token) =>
            {
                Interlocked.Increment(ref invocations);
                if (facts is null || facts.Company != context.Company || facts.Fulfillment != fulfillment || facts.Line != line) return ValueTask.FromResult(new DepartureResult(DepartureCode.NotFound));
                if (!facts.Executable || facts.WarehouseId != warehouse) return ValueTask.FromResult(new DepartureResult(DepartureCode.BusinessPrecondition));
                // A detached read cannot establish that destination remains valid
                // until stock and Fulfillment changes commit together.
                var ready = facts.DestinationReady;
                if (ready is null || facts.Policy is null || facts.Reservations is null) return ValueTask.FromResult(new DepartureResult(DepartureCode.TechnicalFailure));
                if (ready != true) return ValueTask.FromResult(new DepartureResult(DepartureCode.DestinationUnavailable));
                if (facts.Policy is not ReservationPolicy.Required and not ReservationPolicy.Optional) return ValueTask.FromResult(new DepartureResult(DepartureCode.BusinessPrecondition));
                if (!DepartureOccurrence.IsValid(occurrence, clock ?? TimeProvider.System)) return ValueTask.FromResult(new DepartureResult(DepartureCode.InvalidOccurrence));
                if (quantity.Uom == facts.Allocated.Uom && quantity.Amount > facts.Allocated.Amount - facts.Departed.Amount)
                    return ValueTask.FromResult(new DepartureResult(DepartureCode.OverDeparture));
                if (quantity.Uom == facts.OnHand.Uom && quantity.Amount > facts.OnHand.Amount)
                    return ValueTask.FromResult(new DepartureResult(DepartureCode.InsufficientStock));
                try
                {
                    var amounts = DepartureAmounts.Calculate(facts.Allocated, facts.Departed, facts.OnHand, quantity);
                    expected = new(facts.NewId, context.Company, fulfillment.Value, line.Value, facts.GoodId, warehouse, quantity, context.Actor, occurrence, requested);
                    if (facts.Reservations.Any(x => x is null || string.IsNullOrWhiteSpace(x.Id) || x.Remaining is null || x.Remaining.Amount <= 0) ||
                        facts.Reservations.Select(x => x.Id).Distinct(StringComparer.Ordinal).Count() != facts.Reservations.Count ||
                        requested.Any(x => !facts.Reservations.Any(r => r.Id == x.ReservationId && r.Remaining.Uom == x.Quantity.Uom && r.Remaining.Amount >= x.Quantity.Amount)) ||
                        (facts.Policy == ReservationPolicy.Required && requested.Sum(x => x.Quantity.Amount) != quantity.Amount) ||
                        facts.Reservations.Sum(x => x.Remaining.Amount)-requested.Sum(x => x.Quantity.Amount)>amounts.RemainingUndeparted.Amount)
                    { expected = null; return ValueTask.FromResult(new DepartureResult(DepartureCode.ReservationConflict)); }
                    return ValueTask.FromResult(new DepartureResult(DepartureCode.Success, expected, InProgress: true));
                }
                catch (ArgumentException) { expected = null; return ValueTask.FromResult(new DepartureResult(DepartureCode.InvalidInput)); }
                catch (InvalidOperationException) { expected = null; return ValueTask.FromResult(new DepartureResult(DepartureCode.BusinessPrecondition)); }
            }, ct);
            if (result is null) return new(DepartureCode.UnknownOutcome);
            if (result.Code != DepartureCode.Success) return new(result.Code);
            var actual = result.Departure;
            if (actual is null || actual.Company != context.Company || actual.FulfillmentId != fulfillment.Value || actual.LineId != line.Value ||
                actual.WarehouseId != warehouse || actual.Quantity != quantity || actual.OccurredAt != occurrence || !actual.Consumption.SequenceEqual(requested) ||
                !result.InProgress || result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue)) return new(DepartureCode.UnknownOutcome);
            if (result.Replayed ? invocations != 0 : invocations != 1 || expected is null || actual.Id != expected.Id || actual.GoodId != expected.GoodId || actual.Actor != expected.Actor)
                return new(DepartureCode.UnknownOutcome);
            return result;
        }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(DepartureCode.UnknownOutcome); }
    }
}

internal static class DepartureOccurrence
{
    public static bool IsValid(DateTimeOffset occurrence, TimeProvider clock) =>
        occurrence != default && occurrence <= clock.GetUtcNow();
}
