using System;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Inventory.Domain;

// Arithmetic only. This does not record a Departure, consult CP-01, or authorize stock writes.
// The material action must revalidate all owner facts and atomically record its effects.
public sealed record DepartureAmounts(Quantity Departing, Quantity RemainingUndeparted, Quantity RemainingOnHand)
{
    public static DepartureAmounts Calculate(Quantity allocated, Quantity alreadyDeparted, Quantity onHand, Quantity requested)
    {
        ArgumentNullException.ThrowIfNull(allocated); ArgumentNullException.ThrowIfNull(alreadyDeparted);
        ArgumentNullException.ThrowIfNull(onHand); ArgumentNullException.ThrowIfNull(requested);
        if (allocated.Uom != requested.Uom || alreadyDeparted.Uom != requested.Uom || onHand.Uom != requested.Uom ||
            allocated.Amount <= 0 || alreadyDeparted.Amount < 0 || alreadyDeparted.Amount > allocated.Amount ||
            onHand.Amount < 0 || requested.Amount <= 0 || requested.Amount > allocated.Amount - alreadyDeparted.Amount || requested.Amount > onHand.Amount)
            throw new InvalidOperationException("Invalid departure quantities.");
        return new(requested, new Quantity(allocated.Amount - alreadyDeparted.Amount - requested.Amount, requested.Uom),
            new Quantity(onHand.Amount - requested.Amount, requested.Uom));
    }
}
