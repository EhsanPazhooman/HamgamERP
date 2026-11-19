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

public interface IMaintainFulfillmentAuthorizer { ValueTask<bool> CanMaintainAsync(IEffectiveContext context, CancellationToken ct); }
public sealed record FulfillmentMaintenanceFacts(bool IsPlannedWithoutDeparture, IReadOnlyList<PlanningCapacity> CapacityExcludingCurrent);
// The owner transaction checks target version and current lifecycle; capacity excludes this
// plan but includes all other open allocations. It revalidates Sales/Product facts through
// commit and atomically records updated state and owner-issued resulting version.
public interface IMaintainFulfillmentTransaction
{
    ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company, ActorId actor, FulfillmentId id, FulfillmentVersion version,
        Func<PlannedFulfillment, FulfillmentMaintenanceFacts, CancellationToken, ValueTask<PlanFulfillmentResult>> change, CancellationToken ct);
}
public sealed class MaintainPlannedFulfillment(IEffectiveContextAccessor? contexts, IMaintainFulfillmentAuthorizer? authorizer, IMaintainFulfillmentTransaction? transaction)
{
    public async ValueTask<PlanFulfillmentResult> ExecuteAsync(FulfillmentId? id, FulfillmentVersion? version, IReadOnlyList<FulfillmentAllocation>? lines, CancellationToken ct = default)
    {
        if (contexts is null) return new(PlanFulfillmentCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(PlanFulfillmentCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanMaintainAsync(context, ct)) return new(PlanFulfillmentCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(PlanFulfillmentCode.TechnicalFailure); }
        if (id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || lines is null) return new(PlanFulfillmentCode.InvalidInput);
        if (transaction is null) return new(PlanFulfillmentCode.TechnicalFailure);
        var copy = lines.ToArray();
        try
        {
            PlannedFulfillment? expected = null;
            var result = await transaction.ExecuteAsync(context.Company, context.Actor, id, version, (order, facts, token) =>
            {
                if (order.Company != context.Company || order.Id != id) return ValueTask.FromResult(new PlanFulfillmentResult(PlanFulfillmentCode.NotFound));
                if (facts is null || !facts.IsPlannedWithoutDeparture || facts.CapacityExcludingCurrent is null) return ValueTask.FromResult(new PlanFulfillmentResult(PlanFulfillmentCode.BusinessPrecondition));
                try { expected = order.ReviseAllocations(copy, facts.CapacityExcludingCurrent); }
                catch (ArgumentException) { return ValueTask.FromResult(new PlanFulfillmentResult(PlanFulfillmentCode.InvalidInput)); }
                catch (InvalidOperationException) { return ValueTask.FromResult(new PlanFulfillmentResult(PlanFulfillmentCode.BusinessPrecondition)); }
                return ValueTask.FromResult(new PlanFulfillmentResult(PlanFulfillmentCode.Success, expected));
            }, ct);
            if (result.Code != PlanFulfillmentCode.Success) return new(result.Code);
            var actual = result.Fulfillment;
            if (expected is null || actual is null || result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue) ||
                expected.Id != actual.Id || expected.Company != actual.Company || expected.BusinessNumber != actual.BusinessNumber || expected.SalesOrderId != actual.SalesOrderId ||
                expected.WarehouseId != actual.WarehouseId || expected.Cancellation != actual.Cancellation || !expected.Lines.SequenceEqual(actual.Lines) || !expected.WarehouseHistory.SequenceEqual(actual.WarehouseHistory) || !Equals(expected.Destination,actual.Destination) || !expected.DestinationHistory.SequenceEqual(actual.DestinationHistory)) return new(PlanFulfillmentCode.UnknownOutcome);
            return result;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(PlanFulfillmentCode.UnknownOutcome); }
    }
}
