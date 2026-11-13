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

// Provider-free immutable planning candidate. Owner contracts must validate warehouse existence
// and serialize current capacities with creation before any operational binding may execute.
public sealed class PlannedFulfillment
{
    private readonly ReadOnlyCollection<FulfillmentAllocation> lines;
    private PlannedFulfillment(FulfillmentId id, FulfillmentBusinessNumber number, CompanyId company,
        string salesOrderId, string warehouseId, FulfillmentAllocation[] allocations)
    { Id = id; BusinessNumber = number; Company = company; SalesOrderId = salesOrderId; WarehouseId = warehouseId; lines = Array.AsReadOnly(allocations); }
    public FulfillmentId Id { get; }
    public FulfillmentBusinessNumber BusinessNumber { get; }
    public CompanyId Company { get; }
    public string SalesOrderId { get; }
    public string WarehouseId { get; }
    public IReadOnlyList<FulfillmentAllocation> Lines => lines;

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
        ArgumentNullException.ThrowIfNull(proposed);
        var copy = proposed.ToArray();
        if (copy.Any(x => x is not null && lines.Any(old => old.Id == x.Id && old.SalesOrderLineId != x.SalesOrderLineId)))
            throw new ArgumentException("Existing line identity cannot be reassigned.", nameof(proposed));
        return Create(Id, BusinessNumber, Company, SalesOrderId, WarehouseId, copy, capacity);
    }}
