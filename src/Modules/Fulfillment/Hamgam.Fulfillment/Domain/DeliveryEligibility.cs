using System;
using System.Collections.Generic;
using System.Linq;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Fulfillment.Domain;

public sealed record DeliveryLineInput(FulfillmentLineId LineId, Quantity Allocated, Quantity Departed);
public sealed record DeliveredLine(FulfillmentLineId LineId, Quantity Quantity);
// Eligibility calculation only; no Delivery, Document or lifecycle transition is recorded.
// The owner action must validate lifecycle, uniqueness, security and atomic document creation.
public static class DeliveryEligibility
{
    public static IReadOnlyList<DeliveredLine> Calculate(string receiver, IEnumerable<DeliveryLineInput> lines)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(receiver); ArgumentNullException.ThrowIfNull(lines);
        var copy = lines.ToArray();
        if (copy.Length == 0 || copy.Any(x => x is null || x.LineId is null || x.Allocated is null || x.Departed is null) ||
            copy.Select(x => x.LineId).Distinct().Count() != copy.Length ||
            copy.Any(x => x.Allocated.Amount <= 0 || x.Allocated.Uom != x.Departed.Uom || x.Allocated.Amount != x.Departed.Amount))
            throw new InvalidOperationException("Delivery requires fully departed valid lines.");
        return Array.AsReadOnly(copy.Select(x => new DeliveredLine(x.LineId, x.Allocated)).ToArray());
    }
}
