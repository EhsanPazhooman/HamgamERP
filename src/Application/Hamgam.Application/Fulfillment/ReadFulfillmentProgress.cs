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

public enum FulfillmentProgressState { Planned, InProgress, Completed, Cancelled }
public sealed record FulfillmentProgressPart(FulfillmentId Fulfillment, FulfillmentLineId Line, FulfillmentProgressState State, Quantity Allocated, Quantity Departed)
{
    public Quantity Undeparted => new(Allocated.Amount - Departed.Amount, Allocated.Uom);
}
public sealed record FulfillmentProgressFacts(CompanyId Company, string SalesOrderId, string SalesOrderLineId, Quantity Committed, Quantity Delivered, Quantity Terminated, IReadOnlyList<FulfillmentProgressPart> Parts);
public sealed record FulfillmentProgressView(Quantity Committed, Quantity Delivered, Quantity Terminated, Quantity Remaining, Quantity OpenAllocated, Quantity Unallocated, IReadOnlyList<FulfillmentProgressPart> Parts);
public sealed record FulfillmentProgressResult(PlanFulfillmentCode Code, FulfillmentProgressView? View = null);
public interface IFulfillmentProgressAuthorizer { ValueTask<bool> CanReadAsync(IEffectiveContext context, CancellationToken ct); }
// Authoritative complete owner facts across all related Fulfillments, not an advisory projection.
public interface IFulfillmentProgressReader { ValueTask<FulfillmentProgressFacts?> ReadAsync(CompanyId company, string salesOrderId, string salesOrderLineId, CancellationToken ct); }
public sealed class ReadFulfillmentProgress(IEffectiveContextAccessor? contexts, IFulfillmentProgressAuthorizer? authorizer, IFulfillmentProgressReader? reader)
{
    public async ValueTask<FulfillmentProgressResult> ExecuteAsync(string? salesOrderId, string? lineId, CancellationToken ct = default)
    {
        if (contexts is null) return new(PlanFulfillmentCode.ContextUnavailable);
        IEffectiveContext? context;
        try { context = await contexts.GetAsync(ct); if (context?.Actor is null || context.Company is null) return new(PlanFulfillmentCode.ContextUnavailable); if (authorizer is null || !await authorizer.CanReadAsync(context, ct)) return new(PlanFulfillmentCode.Unauthorized); }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(PlanFulfillmentCode.TechnicalFailure); }
        if (string.IsNullOrWhiteSpace(salesOrderId) || string.IsNullOrWhiteSpace(lineId)) return new(PlanFulfillmentCode.InvalidInput);
        if (reader is null) return new(PlanFulfillmentCode.TechnicalFailure);
        try
        {
            var facts = await reader.ReadAsync(context.Company, salesOrderId, lineId, ct);
            if (facts is null || facts.Company != context.Company || facts.SalesOrderId != salesOrderId || facts.SalesOrderLineId != lineId) return new(PlanFulfillmentCode.NotFound);
            if (facts.Committed is null || facts.Delivered is null || facts.Terminated is null || facts.Parts is null) return new(PlanFulfillmentCode.TechnicalFailure);
            var parts = facts.Parts.ToArray(); var unit = facts.Committed.Uom;
            if (facts.Committed.Amount <= 0 || facts.Delivered.Amount < 0 || facts.Terminated.Amount < 0 || facts.Delivered.Uom != unit || facts.Terminated.Uom != unit || facts.Delivered.Amount > facts.Committed.Amount || facts.Terminated.Amount > facts.Committed.Amount - facts.Delivered.Amount ||
                parts.Any(p => p is null || p.Fulfillment is null || p.Line is null || p.Allocated is null || p.Departed is null || p.State is not FulfillmentProgressState.Planned and not FulfillmentProgressState.InProgress and not FulfillmentProgressState.Completed and not FulfillmentProgressState.Cancelled || p.Allocated.Uom != unit || p.Departed.Uom != unit || p.Allocated.Amount <= 0 || p.Departed.Amount < 0 || p.Departed.Amount > p.Allocated.Amount || (p.State is FulfillmentProgressState.Planned or FulfillmentProgressState.Cancelled && p.Departed.Amount != 0) || (p.State == FulfillmentProgressState.Completed && p.Departed.Amount != p.Allocated.Amount)) ||
                parts.Select(p => p.Fulfillment).Distinct().Count() != parts.Length) return new(PlanFulfillmentCode.TechnicalFailure);
            var remaining = facts.Committed.Amount - facts.Delivered.Amount - facts.Terminated.Amount;
            var open = parts.Where(p => p.State is FulfillmentProgressState.Planned or FulfillmentProgressState.InProgress).Sum(p => p.Allocated.Amount);
            if (open > remaining) return new(PlanFulfillmentCode.TechnicalFailure);
            return new(PlanFulfillmentCode.Success, new(facts.Committed, facts.Delivered, facts.Terminated, new(remaining, unit), new(open, unit), new(remaining - open, unit), Array.AsReadOnly(parts)));
        }
        catch (OperationCanceledException) { throw; } catch (Exception) { return new(PlanFulfillmentCode.TechnicalFailure); }
    }
}
