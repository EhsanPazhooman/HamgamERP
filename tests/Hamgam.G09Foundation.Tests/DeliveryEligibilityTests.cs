using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Xunit;

public class DeliveryEligibilityTests
{
    private static DeliveryLineInput Line(decimal departed) => new(new("line"), new(10, new("kg")), new(departed, new("kg")));
    [Fact] public void Fully_departed_quantity_is_derived_and_read_only()
    {
        var lines = new List<DeliveryLineInput> { Line(10) }; var derived = DeliveryEligibility.Calculate("receiver", lines); lines.Clear();
        Assert.Equal(10, Assert.Single(derived).Quantity.Amount); Assert.Throws<NotSupportedException>(() => ((IList<DeliveredLine>)derived).Clear());
    }
    [Fact] public void Partial_empty_and_missing_receiver_are_rejected()
    {
        Assert.Throws<InvalidOperationException>(() => DeliveryEligibility.Calculate("receiver", [Line(9)]));
        Assert.Throws<InvalidOperationException>(() => DeliveryEligibility.Calculate("receiver", []));
        Assert.Throws<ArgumentException>(() => DeliveryEligibility.Calculate(" ", [Line(10)]));
        Assert.Throws<InvalidOperationException>(() => DeliveryEligibility.Calculate("receiver", [Line(10) with { Departed = new(10, new("piece")) }]));
    }
}
