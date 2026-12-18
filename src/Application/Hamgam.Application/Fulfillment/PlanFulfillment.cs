using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Fulfillment;

public enum PlanFulfillmentCode { Success, InvalidInput, ContextUnavailable, Unauthorized, NotFound, BusinessPrecondition, StaleConflict, TechnicalFailure, UnknownOutcome, CorrelationConflict, InProgress, NotApplied }
public sealed record FulfillmentVersion(string OpaqueValue);
public sealed record PlanFulfillmentResult(PlanFulfillmentCode Code, PlannedFulfillment? Fulfillment = null, FulfillmentVersion? Version = null, FulfillmentProgressState? State = null, bool Replayed=false);
public interface IPlanFulfillmentAuthorizer { ValueTask<bool> CanPlanAsync(IEffectiveContext context, CancellationToken ct); }
public sealed record PlanAllocation(FulfillmentId Id, FulfillmentBusinessNumber Number, IReadOnlyList<PlanningCapacity> Capacity);
// The Fulfillment owner transaction checks authoritative Sales version and executable capacity,
// serializes open allocations and issuance, revalidates owner facts through commit and records
// the complete outcome atomically. No production implementation is supplied.
public interface IPlanFulfillmentTransaction
{
    ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company, ActorId actor, SalesOrderId source, SalesOrderVersion expectedSourceVersion,
        Func<SalesOrderDraft, PlanAllocation, CancellationToken, ValueTask<PlanFulfillmentResult>> decide, CancellationToken ct);
}
public interface ICorrelatedPlanFulfillmentTransaction
{
    ValueTask<PlanFulfillmentResult> ExecuteCorrelatedAsync(CompanyId company,ActorId actor,SalesOrderId source,SalesOrderVersion version,Hamgam.Fulfillment.Persistence.FulfillmentCreateCorrelation correlation,
        Func<SalesOrderDraft,PlanAllocation,CancellationToken,ValueTask<PlanFulfillmentResult>> decide,CancellationToken ct);
    ValueTask<PlanFulfillmentResult> RecoverAsync(CompanyId company,Hamgam.Fulfillment.Persistence.FulfillmentCreateCorrelation correlation,CancellationToken ct);
}
public sealed class PlanFulfillment(IEffectiveContextAccessor? contexts, IPlanFulfillmentAuthorizer? authorizer,
    IWarehouseStore? warehouses, IPlanFulfillmentTransaction? transaction, TimeProvider? clock = null)
{
    public async ValueTask<PlanFulfillmentResult> ExecuteAsync(SalesOrderId? source, SalesOrderVersion? expectedSourceVersion,
        WarehouseId? warehouse, IReadOnlyList<FulfillmentAllocation>? lines, CancellationToken ct = default)
        => await ExecuteWithDestinationAsync(source,expectedSourceVersion,warehouse,lines,null,ct);

    public async ValueTask<PlanFulfillmentResult> ExecuteWithDestinationAsync(SalesOrderId? source, SalesOrderVersion? expectedSourceVersion,
        WarehouseId? warehouse, IReadOnlyList<FulfillmentAllocation>? lines, FulfillmentDestination? destination, CancellationToken ct = default,string? requestKey=null,bool recoverOnly=false)
    {
        if (contexts is null) return new(PlanFulfillmentCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(PlanFulfillmentCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanPlanAsync(context, ct)) return new(PlanFulfillmentCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(PlanFulfillmentCode.TechnicalFailure); }
        if (source is null || expectedSourceVersion is null || string.IsNullOrWhiteSpace(expectedSourceVersion.OpaqueValue) || warehouse is null || lines is null) return new(PlanFulfillmentCode.InvalidInput);
        if (warehouses is null || transaction is null) return new(PlanFulfillmentCode.TechnicalFailure);
        var requested = lines.ToArray();
        try
        {
            Hamgam.Fulfillment.Persistence.FulfillmentCreateCorrelation? correlation=null;
            if(requestKey is not null)
            {
                if(string.IsNullOrWhiteSpace(requestKey) || requestKey.Length > 200 || requested.Any(x=>x is null || x.Id is null || x.Quantity is null)) return new(PlanFulfillmentCode.InvalidInput);
                correlation=new(JsonSerializer.SerializeToUtf8Bytes(new[] { context.Actor.Value,requestKey }),JsonSerializer.SerializeToUtf8Bytes(new {
                    source=source.Value,version=expectedSourceVersion.OpaqueValue,warehouse=warehouse.Value,
                    lines=requested.Select(x=>new { id=x.Id.Value,source=x.SalesOrderLineId,amount=x.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value }).ToArray(),
                    destinationContext=destination?.Context.ToArray(),destinationAddress=destination?.Address.ToArray() }));
            }
            if(recoverOnly)
                return correlation is null || transaction is not ICorrelatedPlanFulfillmentTransaction recover ? new(PlanFulfillmentCode.TechnicalFailure) : await recover.RecoverAsync(context.Company,correlation,ct);
            PlannedFulfillment? expected = null;
            async ValueTask<PlanFulfillmentResult> Decide(SalesOrderDraft order,PlanAllocation allocation,CancellationToken token)
            {
                if (order.Company != context.Company || order.Id != source) return new(PlanFulfillmentCode.NotFound);
                if (order.Commitment is null) return new(PlanFulfillmentCode.BusinessPrecondition);
                var wh = await warehouses.FindAsync(context.Company, warehouse, token);
                if (wh is null || wh.Company != context.Company || wh.Id != warehouse) return new(PlanFulfillmentCode.BusinessPrecondition);
                if (requested.Any(x => x is null || x.Quantity is null || !order.Commitment.Lines.Any(l => l.Id.Value == x.SalesOrderLineId && l.ProductKind == CommittedProductKind.Good && l.Quantity.Uom == x.Quantity.Uom)) ||
                    allocation.Capacity is null || allocation.Capacity.Any(c => c is null || c.Remaining is null || !order.Commitment.Lines.Any(l => l.Id.Value == c.SalesOrderLineId && l.ProductKind == CommittedProductKind.Good && l.Quantity.Uom == c.Remaining.Uom && c.Remaining.Amount <= l.Quantity.Amount)))
                    return new(PlanFulfillmentCode.BusinessPrecondition);
                try {
                    expected = PlannedFulfillment.Create(allocation.Id, allocation.Number, context.Company, source.Value, warehouse.Value, requested, allocation.Capacity);
                    if(destination is not null) expected=expected.ChangeDestination(destination,context.Actor,(clock ?? TimeProvider.System).GetUtcNow());
                }
                catch (ArgumentException) { return new(PlanFulfillmentCode.InvalidInput); }
                catch (InvalidOperationException) { return new(PlanFulfillmentCode.BusinessPrecondition); }
                return new(PlanFulfillmentCode.Success, expected);
            }
            var result=correlation is null ? await transaction.ExecuteAsync(context.Company,context.Actor,source,expectedSourceVersion,Decide,ct) :
                transaction is ICorrelatedPlanFulfillmentTransaction correlated ? await correlated.ExecuteCorrelatedAsync(context.Company,context.Actor,source,expectedSourceVersion,correlation,Decide,ct) : new(PlanFulfillmentCode.TechnicalFailure);
            if (result.Code != PlanFulfillmentCode.Success) return new(result.Code);
            var actual = result.Fulfillment;
            if(result.Replayed) return actual is not null && actual.Company==context.Company && actual.SalesOrderId==source.Value && actual.WarehouseId==warehouse.Value && actual.Lines.SequenceEqual(requested) && result.Version is not null ? result : new(PlanFulfillmentCode.UnknownOutcome);
            if (expected is null || actual is null || result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue) ||
                actual.Id != expected.Id || actual.Company != expected.Company || actual.BusinessNumber != expected.BusinessNumber || actual.SalesOrderId != expected.SalesOrderId || actual.WarehouseId != expected.WarehouseId || actual.Cancellation != expected.Cancellation || !actual.Lines.SequenceEqual(expected.Lines) || !actual.WarehouseHistory.SequenceEqual(expected.WarehouseHistory) || !Equals(actual.Destination,expected.Destination) || !actual.DestinationHistory.SequenceEqual(expected.DestinationHistory))
                return new(PlanFulfillmentCode.UnknownOutcome);
            return result;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(PlanFulfillmentCode.UnknownOutcome); }
    }
}
