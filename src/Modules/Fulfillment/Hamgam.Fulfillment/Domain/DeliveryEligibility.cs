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
        if (!IsFullyDeparted(copy))
            throw new InvalidOperationException("Delivery requires fully departed valid lines.");
        return Array.AsReadOnly(copy.Select(x => new DeliveredLine(x.LineId, x.Allocated)).ToArray());
    }

    public static bool IsFullyDeparted(IReadOnlyCollection<DeliveryLineInput> lines) =>
        lines.Count > 0 && lines.All(x => x?.LineId is not null && x.Allocated is not null && x.Departed is not null &&
            x.Allocated.Amount > 0 && x.Allocated == x.Departed) &&
        lines.Select(x => x.LineId).Distinct().Count() == lines.Count;
}
