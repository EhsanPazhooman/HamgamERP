using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Xunit;

public class DepartureAmountsTests
{
    private static Quantity Q(decimal value) => new(value, new("kg"));
    [Fact] public void Partial_reservation_consumption_and_release_preserve_original_quantity()
    {
        static byte[] Bits(decimal value)=>decimal.GetBits(value).SelectMany(BitConverter.GetBytes).ToArray();
        var consumed=new InventoryReservationFactRow { Sequence=0,Kind=1,DepartureId=[1],AmountBits=Bits(20) };
        var released=new InventoryReservationFactRow { Sequence=1,Kind=2,AmountBits=Bits(30) };
        Assert.Equal(30,SqlStockDepartureStore.ReservationRemaining(50,[consumed]));
        Assert.Equal(0,SqlStockDepartureStore.ReservationRemaining(50,[consumed,released]));
        released.AmountBits=Bits(31);
        Assert.Throws<InvalidOperationException>(()=>SqlStockDepartureStore.ReservationRemaining(50,[consumed,released]));
        released.AmountBits=Bits(30); released.DepartureId=[1];
        Assert.Throws<InvalidOperationException>(()=>SqlStockDepartureStore.ReservationRemaining(50,[consumed,released]));
    }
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
