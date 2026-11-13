using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Fulfillment.Domain;

public sealed record DeliveryId { public DeliveryId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; } public string Value { get; } }
public sealed record DeliveryDocumentId { public DeliveryDocumentId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; } public string Value { get; } }
public sealed record DeliveryDocumentNumber { public DeliveryDocumentNumber(string value) { ArgumentException.ThrowIfNullOrWhiteSpace(value); Value = value; } public string Value { get; } }
public sealed record DeliveryMaterialLine(FulfillmentLineId LineId, string SalesOrderLineId, Quantity Quantity);

// Opaque historical content supplied and verified by the destination owner; no address fields,
// encoding or completeness policy are selected here. Production owner binding is still required.
public sealed class HistoricalDestinationSnapshot
{
    private readonly ReadOnlyCollection<byte> content;
    public HistoricalDestinationSnapshot(IEnumerable<byte> content)
    {
        ArgumentNullException.ThrowIfNull(content); var copy = content.ToArray();
        if (copy.Length == 0) throw new ArgumentException("Historical destination content is required.", nameof(content));
        this.content = Array.AsReadOnly(copy);
    }
    public IReadOnlyList<byte> Content => content;
}

public sealed class SuccessfulDelivery
{
    private readonly ReadOnlyCollection<DeliveryMaterialLine> lines;
    public SuccessfulDelivery(DeliveryId id, CompanyId company, FulfillmentId fulfillment, string receiver,
        HistoricalDestinationSnapshot destination, ActorId actor, DateTimeOffset occurrence, IEnumerable<DeliveryMaterialLine> delivered)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(fulfillment);
        ArgumentException.ThrowIfNullOrWhiteSpace(receiver); ArgumentNullException.ThrowIfNull(destination); ArgumentNullException.ThrowIfNull(actor); ArgumentNullException.ThrowIfNull(delivered);
        var copy = delivered.ToArray();
        if (copy.Length == 0 || copy.Any(x => x is null || x.LineId is null || string.IsNullOrWhiteSpace(x.SalesOrderLineId) || x.Quantity is null || x.Quantity.Amount <= 0) || copy.Select(x => x.LineId).Distinct().Count() != copy.Length || copy.Select(x => x.SalesOrderLineId).Distinct(StringComparer.Ordinal).Count() != copy.Length)
            throw new ArgumentException("Invalid delivered lines.", nameof(delivered));
        Id = id; Company = company; Fulfillment = fulfillment; Receiver = receiver; Destination = destination; Actor = actor; Occurrence = occurrence; lines = Array.AsReadOnly(copy);
    }
    public DeliveryId Id { get; } public CompanyId Company { get; } public FulfillmentId Fulfillment { get; }
    public string Receiver { get; } public HistoricalDestinationSnapshot Destination { get; } public ActorId Actor { get; }
    public DateTimeOffset Occurrence { get; } public IReadOnlyList<DeliveryMaterialLine> Lines => lines;
}

public sealed class DeliveryDocument
{
    public DeliveryDocument(DeliveryDocumentId id, DeliveryDocumentNumber number, SuccessfulDelivery delivery)
    { ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(number); ArgumentNullException.ThrowIfNull(delivery); Id = id; Number = number; Delivery = delivery; }
    public DeliveryDocumentId Id { get; } public DeliveryDocumentNumber Number { get; }
    // The immutable linked fact is the document's authoritative material snapshot.
    public SuccessfulDelivery Delivery { get; }
}
