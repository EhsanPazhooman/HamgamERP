using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Fulfillment.Domain;

public sealed record FulfillmentId
{
    public FulfillmentId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed record FulfillmentLineId
{
    public FulfillmentLineId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed record FulfillmentBusinessNumber
{
    public FulfillmentBusinessNumber(string value) { ArgumentException.ThrowIfNullOrWhiteSpace(value); Value = value; }
    public string Value { get; }
}
// Supplied by a coordinator from authoritative Sales/Product owner facts at action time.
// This value does not itself certify source existence, authorization or transaction consistency.
public sealed record PlanningCapacity(string SalesOrderId, string SalesOrderLineId, CompanyId Company,
    bool IsCommittedAndExecutable, bool IsGood, Quantity Remaining, Quantity OpenAllocated);
public sealed record FulfillmentAllocation(FulfillmentLineId Id, string SalesOrderLineId, Quantity Quantity);
public sealed record WarehouseChange(string Previous, string Current, ActorId Actor, DateTimeOffset At);
public sealed record FulfillmentCancellation(ActorId Actor, DateTimeOffset At, string Reason);

// Provider-free immutable planning candidate. Owner contracts must validate warehouse existence
// and serialize current capacities with creation before any operational binding may execute.
public sealed class PlannedFulfillment
{
    private readonly ReadOnlyCollection<FulfillmentAllocation> lines;
    private readonly ReadOnlyCollection<WarehouseChange> warehouseHistory;
    private PlannedFulfillment(FulfillmentId id, FulfillmentBusinessNumber number, CompanyId company,
        string salesOrderId, string warehouseId, FulfillmentAllocation[] allocations, IEnumerable<WarehouseChange>? history = null, FulfillmentCancellation? cancellation = null)
    { Id = id; BusinessNumber = number; Company = company; SalesOrderId = salesOrderId; WarehouseId = warehouseId; lines = Array.AsReadOnly(allocations); warehouseHistory = Array.AsReadOnly((history ?? Array.Empty<WarehouseChange>()).ToArray()); Cancellation = cancellation; }
    public FulfillmentId Id { get; }
    public FulfillmentBusinessNumber BusinessNumber { get; }
    public CompanyId Company { get; }
    public string SalesOrderId { get; }
    public string WarehouseId { get; }
    public IReadOnlyList<FulfillmentAllocation> Lines => lines;
    public IReadOnlyList<WarehouseChange> WarehouseHistory => warehouseHistory;
    public FulfillmentCancellation? Cancellation { get; }

    public static PlannedFulfillment Create(FulfillmentId id, FulfillmentBusinessNumber number, CompanyId company,
        string salesOrderId, string warehouseId, IEnumerable<FulfillmentAllocation> allocations, IEnumerable<PlanningCapacity> capacity)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(number); ArgumentNullException.ThrowIfNull(company);
        InternalIdentityKeyV1.Validate(salesOrderId); InternalIdentityKeyV1.Validate(warehouseId);
        ArgumentNullException.ThrowIfNull(allocations); ArgumentNullException.ThrowIfNull(capacity);
        var items = allocations.ToArray(); var facts = capacity.ToArray();
        if (items.Length == 0 || items.Any(x => x is null || x.Id is null || x.Quantity is null) ||
            items.Select(x => x.Id).Distinct().Count() != items.Length || items.Select(x => x.SalesOrderLineId).Distinct(StringComparer.Ordinal).Count() != items.Length ||
            facts.Any(x => x is null || x.Remaining is null || x.OpenAllocated is null) || facts.Select(x => x.SalesOrderLineId).Distinct(StringComparer.Ordinal).Count() != facts.Length)
            throw new ArgumentException("Invalid allocation or capacity identity.");
        foreach (var item in items)
        {
            InternalIdentityKeyV1.Validate(item.SalesOrderLineId);
            var fact = facts.SingleOrDefault(x => x.SalesOrderLineId == item.SalesOrderLineId);
            if (fact is null || fact.Company != company || fact.SalesOrderId != salesOrderId || !fact.IsCommittedAndExecutable || !fact.IsGood ||
                item.Quantity.Amount <= 0 || fact.Remaining.Amount < 0 || fact.OpenAllocated.Amount < 0 ||
                item.Quantity.Uom != fact.Remaining.Uom || item.Quantity.Uom != fact.OpenAllocated.Uom ||
                fact.OpenAllocated.Amount > fact.Remaining.Amount || item.Quantity.Amount > fact.Remaining.Amount - fact.OpenAllocated.Amount)
                throw new InvalidOperationException("Allocation exceeds valid source capacity.");
        }
        return new(id, number, company, salesOrderId, warehouseId, items);
    }
    // The owner action must establish Planned/no departure before calling this operation.
    // Capacity must exclude this fulfillment's existing allocations and include all other open plans.
    public PlannedFulfillment ReviseAllocations(IEnumerable<FulfillmentAllocation> proposed, IEnumerable<PlanningCapacity> capacity)
    {
        if (Cancellation is not null) throw new InvalidOperationException("Cancelled fulfillment is final.");
        ArgumentNullException.ThrowIfNull(proposed);
        var copy = proposed.ToArray();
        if (copy.Any(x => x is not null && lines.Any(old => old.Id == x.Id && old.SalesOrderLineId != x.SalesOrderLineId)))
            throw new ArgumentException("Existing line identity cannot be reassigned.", nameof(proposed));
        var revised = Create(Id, BusinessNumber, Company, SalesOrderId, WarehouseId, copy, capacity);
        return new(Id, BusinessNumber, Company, SalesOrderId, WarehouseId, revised.lines.ToArray(), warehouseHistory);
    }
    // Lifecycle and reservation eligibility must be established by the owner transaction.
    public PlannedFulfillment ChangeWarehouse(string warehouseId, ActorId actor, DateTimeOffset at)
    {
        if (Cancellation is not null) throw new InvalidOperationException("Cancelled fulfillment is final.");
        InternalIdentityKeyV1.Validate(warehouseId); ArgumentNullException.ThrowIfNull(actor);
        if (warehouseId == WarehouseId) return this;
        return new(Id, BusinessNumber, Company, SalesOrderId, warehouseId, lines.ToArray(),
            warehouseHistory.Append(new WarehouseChange(WarehouseId, warehouseId, actor, at)));
    }
    // The transaction must verify no departure and coordinate inventory release before committing.
    public PlannedFulfillment Cancel(ActorId actor, DateTimeOffset at, string reason)
    {
        if (Cancellation is not null) throw new InvalidOperationException("Cancelled fulfillment is final.");
        ArgumentNullException.ThrowIfNull(actor); ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new(Id, BusinessNumber, Company, SalesOrderId, WarehouseId, lines.ToArray(), warehouseHistory,
            new FulfillmentCancellation(actor, at, reason));
    }
}
