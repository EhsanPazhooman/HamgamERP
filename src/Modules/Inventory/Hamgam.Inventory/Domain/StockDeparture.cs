using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Inventory.Domain;

public sealed record StockDepartureId
{
    public StockDepartureId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed record ReservationConsumption(string ReservationId, Quantity Quantity);

// Constructed after owner validation; persistence and lifecycle effects belong to the transaction.
public sealed class StockDeparture
{
    private readonly ReadOnlyCollection<ReservationConsumption> consumption;
    public StockDeparture(StockDepartureId id, CompanyId company, string fulfillmentId, string lineId, string goodId,
        string warehouseId, Quantity quantity, ActorId actor, DateTimeOffset occurredAt, IEnumerable<ReservationConsumption> mapping)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(quantity);
        ArgumentNullException.ThrowIfNull(actor); ArgumentNullException.ThrowIfNull(mapping);
        InternalIdentityKeyV1.Validate(fulfillmentId); InternalIdentityKeyV1.Validate(lineId); InternalIdentityKeyV1.Validate(goodId); InternalIdentityKeyV1.Validate(warehouseId);
        var items = mapping.ToArray();
        if (quantity.Amount <= 0 || items.Any(x => x is null || string.IsNullOrWhiteSpace(x.ReservationId) || x.Quantity is null || x.Quantity.Amount <= 0 || x.Quantity.Uom != quantity.Uom) ||
            items.Select(x => x.ReservationId).Distinct(StringComparer.Ordinal).Count() != items.Length || items.Sum(x => x.Quantity.Amount) > quantity.Amount)
            throw new ArgumentException("Invalid departure or reservation mapping.");
        Id = id; Company = company; FulfillmentId = fulfillmentId; LineId = lineId; GoodId = goodId; WarehouseId = warehouseId;
        Quantity = quantity; Actor = actor; OccurredAt = occurredAt; consumption = Array.AsReadOnly(items);
    }
    public StockDepartureId Id { get; }
    public CompanyId Company { get; }
    public string FulfillmentId { get; }
    public string LineId { get; }
    public string GoodId { get; }
    public string WarehouseId { get; }
    public Quantity Quantity { get; }
    public ActorId Actor { get; }
    public DateTimeOffset OccurredAt { get; }
    public IReadOnlyList<ReservationConsumption> Consumption => consumption;
}
