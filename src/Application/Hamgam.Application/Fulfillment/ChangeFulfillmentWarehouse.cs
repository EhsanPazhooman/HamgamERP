using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;

namespace Hamgam.Application.Fulfillment;

public interface IWarehouseChangeAuthorizer { ValueTask<bool> CanChangeWarehouseAsync(IEffectiveContext context, CancellationToken ct); }
// Inventory-owned authoritative reservation references, not a release operation.
public interface IFulfillmentReservationReader { ValueTask<IReadOnlyList<WarehouseId>?> ActiveWarehouseIdsAsync(CompanyId company, FulfillmentId id, CancellationToken ct); }
// Owner loads/version-checks Planned target and verifies no departure; all owner facts remain
// consistent until atomic state/history/result version commit. No production binding is supplied.
public interface IWarehouseChangeTransaction
{
    ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company, ActorId actor, FulfillmentId id, FulfillmentVersion version,
        Func<PlannedFulfillment, bool, CancellationToken, ValueTask<PlanFulfillmentResult>> change, CancellationToken ct);
}
public sealed class ChangeFulfillmentWarehouse(IEffectiveContextAccessor? contexts, IWarehouseChangeAuthorizer? authorizer,
    IWarehouseStore? warehouses, IFulfillmentReservationReader? reservations, IWarehouseChangeTransaction? transaction, TimeProvider clock)
{
    public async ValueTask<PlanFulfillmentResult> ExecuteAsync(FulfillmentId? id, FulfillmentVersion? version, WarehouseId? warehouse, CancellationToken ct = default)
    {
        if (contexts is null) return new(PlanFulfillmentCode.ContextUnavailable);
        IEffectiveContext? context;
        try { context = await contexts.GetAsync(ct); if (context?.Actor is null || context.Company is null) return new(PlanFulfillmentCode.ContextUnavailable); if (authorizer is null || !await authorizer.CanChangeWarehouseAsync(context, ct)) return new(PlanFulfillmentCode.Unauthorized); }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(PlanFulfillmentCode.TechnicalFailure); }
        if (id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || warehouse is null) return new(PlanFulfillmentCode.InvalidInput);
        if (transaction is null || warehouses is null || reservations is null || clock is null) return new(PlanFulfillmentCode.TechnicalFailure);
        try
        {
            PlannedFulfillment? expected = null;
            var result = await transaction.ExecuteAsync(context.Company, context.Actor, id, version, async (order, planned, token) =>
            {
                if (order.Id != id || order.Company != context.Company) return new(PlanFulfillmentCode.NotFound);
                if (!planned || order.Cancellation is not null) return new(PlanFulfillmentCode.BusinessPrecondition);
                var target = await warehouses.FindAsync(context.Company, warehouse, token);
                if (target is null || target.Company != context.Company || target.Id != warehouse) return new(PlanFulfillmentCode.BusinessPrecondition);
                var active = await reservations.ActiveWarehouseIdsAsync(context.Company, id, token);
                if (active is null) return new(PlanFulfillmentCode.TechnicalFailure);
                if (active.Any(x => x is null || x != warehouse)) return new(PlanFulfillmentCode.BusinessPrecondition);
                expected = order.ChangeWarehouse(warehouse.Value, context.Actor, clock.GetUtcNow());
                return new(PlanFulfillmentCode.Success, expected);
            }, ct);
            if (result.Code != PlanFulfillmentCode.Success) return new(result.Code);
            var actual = result.Fulfillment;
            if (expected is null || actual is null || result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue) ||
                expected.Id != actual.Id || expected.Company != actual.Company || expected.BusinessNumber != actual.BusinessNumber || expected.SalesOrderId != actual.SalesOrderId ||
                expected.WarehouseId != actual.WarehouseId || expected.Cancellation != actual.Cancellation || !expected.Lines.SequenceEqual(actual.Lines) || !expected.WarehouseHistory.SequenceEqual(actual.WarehouseHistory) || !Equals(expected.Destination,actual.Destination) || !expected.DestinationHistory.SequenceEqual(actual.DestinationHistory)) return new(PlanFulfillmentCode.UnknownOutcome);
            return result;
        }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(PlanFulfillmentCode.UnknownOutcome); }
    }
}
