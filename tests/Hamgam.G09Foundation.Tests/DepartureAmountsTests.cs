using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Domain;
using Xunit;

public class DepartureAmountsTests
{
    private static Quantity Q(decimal value) => new(value, new("kg"));
    [Fact] public void Partial_and_final_departures_calculate_without_delivery()
    {
        var first = DepartureAmounts.Calculate(Q(100), Q(0), Q(120), Q(60));
        Assert.Equal(40, first.RemainingUndeparted.Amount); Assert.Equal(60, first.RemainingOnHand.Amount);
        var last = DepartureAmounts.Calculate(Q(100), Q(60), first.RemainingOnHand, Q(40));
        Assert.Equal(0, last.RemainingUndeparted.Amount); Assert.Equal(20, last.RemainingOnHand.Amount);
    }
    [Fact] public void Insufficient_stock_line_cap_and_unit_mismatch_are_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => DepartureAmounts.Calculate(Q(100), Q(60), Q(100), Q(50)));
        Assert.Throws<InvalidOperationException>(() => DepartureAmounts.Calculate(Q(100), Q(0), Q(10), Q(30)));
        Assert.Throws<InvalidOperationException>(() => DepartureAmounts.Calculate(Q(100), Q(0), Q(100), new(1, new("piece"))));
        Assert.Throws<InvalidOperationException>(() => DepartureAmounts.Calculate(Q(100), Q(0), Q(100), Q(0)));
    }
}
