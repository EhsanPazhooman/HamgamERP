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
public sealed class FulfillmentDestination : IEquatable<FulfillmentDestination>
{
    private readonly ReadOnlyCollection<byte> context;
    private readonly ReadOnlyCollection<byte> address;
    public FulfillmentDestination(IEnumerable<byte> context, IEnumerable<byte> address)
    {
        ArgumentNullException.ThrowIfNull(context); ArgumentNullException.ThrowIfNull(address);
        var c=context.ToArray(); var a=address.ToArray();
        if(c.Length==0 || a.Length==0) throw new ArgumentException("Destination context and address snapshot are required.");
        this.context=Array.AsReadOnly(c); this.address=Array.AsReadOnly(a);
    }
    public IReadOnlyList<byte> Context=>context;
    public IReadOnlyList<byte> Address=>address;
    public bool Equals(FulfillmentDestination? other)=>other is not null && context.SequenceEqual(other.context) && address.SequenceEqual(other.address);
    public override bool Equals(object? other)=>Equals(other as FulfillmentDestination);
    public override int GetHashCode() { var hash=new HashCode(); foreach(var b in context) hash.Add(b); foreach(var b in address) hash.Add(b); return hash.ToHashCode(); }
}
public sealed record DestinationChange(FulfillmentDestination? Previous,FulfillmentDestination Current,ActorId Actor,DateTimeOffset At);

// Provider-free immutable planning candidate. Owner contracts must validate warehouse existence
// and serialize current capacities with creation before any operational binding may execute.
public sealed class PlannedFulfillment
{
    private readonly ReadOnlyCollection<FulfillmentAllocation> lines;
    private readonly ReadOnlyCollection<WarehouseChange> warehouseHistory;
    private readonly ReadOnlyCollection<DestinationChange> destinationHistory;
    private PlannedFulfillment(FulfillmentId id, FulfillmentBusinessNumber number, CompanyId company,
        string salesOrderId, string warehouseId, FulfillmentAllocation[] allocations, IEnumerable<WarehouseChange>? history = null, FulfillmentCancellation? cancellation = null,
        FulfillmentDestination? destination = null, IEnumerable<DestinationChange>? destinationChanges = null)
    { Id = id; BusinessNumber = number; Company = company; SalesOrderId = salesOrderId; WarehouseId = warehouseId; lines = Array.AsReadOnly(allocations); warehouseHistory = Array.AsReadOnly((history ?? Array.Empty<WarehouseChange>()).ToArray()); Cancellation = cancellation; Destination=destination; destinationHistory=Array.AsReadOnly((destinationChanges ?? Array.Empty<DestinationChange>()).ToArray()); }
    public FulfillmentId Id { get; }
    public FulfillmentBusinessNumber BusinessNumber { get; }
    public CompanyId Company { get; }
    public string SalesOrderId { get; }
    public string WarehouseId { get; }
    public IReadOnlyList<FulfillmentAllocation> Lines => lines;
    public IReadOnlyList<WarehouseChange> WarehouseHistory => warehouseHistory;
    public FulfillmentCancellation? Cancellation { get; }
    public FulfillmentDestination? Destination { get; }
    public IReadOnlyList<DestinationChange> DestinationHistory => destinationHistory;

    // Restore only stored historical facts; current capacity and lifecycle authority remain
    // the responsibility of their owners and cannot be reconstructed from today's values.
    public static PlannedFulfillment Restore(FulfillmentId id, FulfillmentBusinessNumber number, CompanyId company,
        string salesOrderId, string warehouseId, IEnumerable<FulfillmentAllocation> allocations,
        IEnumerable<WarehouseChange> history, FulfillmentCancellation? cancellation, FulfillmentDestination? destination=null, IEnumerable<DestinationChange>? destinationChanges=null)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(number); ArgumentNullException.ThrowIfNull(company);
        ArgumentNullException.ThrowIfNull(allocations); ArgumentNullException.ThrowIfNull(history);
        InternalIdentityKeyV1.Validate(salesOrderId); InternalIdentityKeyV1.Validate(warehouseId);
        var lines=allocations.ToArray(); var changes=history.ToArray();
        if(lines.Length==0 || lines.Any(l=>l is null || l.Id is null || l.Quantity is null || l.Quantity.Amount<=0) ||
            lines.Select(l=>l.Id).Distinct().Count()!=lines.Length || lines.Select(l=>l.SalesOrderLineId).Distinct(StringComparer.Ordinal).Count()!=lines.Length)
            throw new ArgumentException("Invalid stored allocations.",nameof(allocations));
        foreach(var line in lines) InternalIdentityKeyV1.Validate(line.SalesOrderLineId);
        foreach(var change in changes) {
            if(change is null || change.Actor is null) throw new ArgumentException("Invalid warehouse history.",nameof(history));
            InternalIdentityKeyV1.Validate(change.Previous); InternalIdentityKeyV1.Validate(change.Current);
            if(change.Previous==change.Current) throw new ArgumentException("Invalid warehouse history.",nameof(history));
        }
        if(changes.Where((change,index)=>index>0 && changes[index-1].Current!=change.Previous).Any() || (changes.Length>0 && changes[^1].Current!=warehouseId)) throw new ArgumentException("Inconsistent warehouse history.",nameof(history));
        if(cancellation is not null && (cancellation.Actor is null || string.IsNullOrWhiteSpace(cancellation.Reason))) throw new ArgumentException("Incomplete cancellation.",nameof(cancellation));
        var destinations=(destinationChanges ?? Array.Empty<DestinationChange>()).ToArray();
        if(destinations.Any(x=>x is null || x.Current is null || x.Actor is null) ||
            destinations.Where((x,i)=>i==0 ? x.Previous is not null : !Equals(x.Previous,destinations[i-1].Current)).Any() ||
            (destinations.Length==0 ? destination is not null : !Equals(destinations[^1].Current,destination)))
            throw new ArgumentException("Inconsistent destination history.",nameof(destinationChanges));
        return new(id,number,company,salesOrderId,warehouseId,lines,changes,cancellation,destination,destinations);
    }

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
        return new(Id, BusinessNumber, Company, SalesOrderId, WarehouseId, revised.lines.ToArray(), warehouseHistory, null, Destination, destinationHistory);
    }
    // Lifecycle and reservation eligibility must be established by the owner transaction.
    public PlannedFulfillment ChangeWarehouse(string warehouseId, ActorId actor, DateTimeOffset at)
    {
        if (Cancellation is not null) throw new InvalidOperationException("Cancelled fulfillment is final.");
        InternalIdentityKeyV1.Validate(warehouseId); ArgumentNullException.ThrowIfNull(actor);
        if (warehouseId == WarehouseId) return this;
        return new(Id, BusinessNumber, Company, SalesOrderId, warehouseId, lines.ToArray(),
            warehouseHistory.Append(new WarehouseChange(WarehouseId, warehouseId, actor, at)), null, Destination, destinationHistory);
    }
    // The transaction must verify no departure and coordinate inventory release before committing.
    public PlannedFulfillment Cancel(ActorId actor, DateTimeOffset at, string reason)
    {
        if (Cancellation is not null) throw new InvalidOperationException("Cancelled fulfillment is final.");
        ArgumentNullException.ThrowIfNull(actor); ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        return new(Id, BusinessNumber, Company, SalesOrderId, WarehouseId, lines.ToArray(), warehouseHistory,
            new FulfillmentCancellation(actor, at, reason),Destination,destinationHistory);
    }
    // The owner transaction establishes Planned state and absence of Departure.
    public PlannedFulfillment ChangeDestination(FulfillmentDestination destination,ActorId actor,DateTimeOffset at)
    {
        if(Cancellation is not null) throw new InvalidOperationException("Cancelled fulfillment is final.");
        ArgumentNullException.ThrowIfNull(destination); ArgumentNullException.ThrowIfNull(actor);
        if(Equals(Destination,destination)) return this;
        return new(Id,BusinessNumber,Company,SalesOrderId,WarehouseId,lines.ToArray(),warehouseHistory,null,destination,
            destinationHistory.Append(new DestinationChange(Destination,destination,actor,at)));
    }
}
