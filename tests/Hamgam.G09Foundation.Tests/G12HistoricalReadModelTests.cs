using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

public class G12HistoricalReadModelTests
{
    [Fact] public void Delivery_document_restores_one_linked_historical_fact_and_copies_destination()
    {
        var row=new DeliveryHistoryRow { Company="c",DeliveryId="d",FulfillmentId="f",DocumentId="doc",DocumentNumber="N",Receiver="receiver",Actor="actor",OccurredAt=DateTimeOffset.UnixEpoch,Destination=[1,2],
            Lines=[new(){Company="c",DeliveryId="d",Position=0,FulfillmentLineId="fl",SalesLineId="sl",Amount=2,Uom="kg"}] };
        var result=DeliveryHistoryMapper.Restore(row);Assert.Same(result.Delivery,result.Document.Delivery);Assert.Equal("sl",Assert.Single(result.Delivery.Lines).SalesOrderLineId);
        row.Destination[0]=9;row.Lines.Clear();Assert.Equal(1,result.Delivery.Destination.Content[0]);Assert.Single(result.Document.Delivery.Lines);
    }
    [Fact] public void Delivery_restore_rejects_foreign_and_incomplete_history()
    {
        var row=new DeliveryHistoryRow { Company="c",DeliveryId="d",FulfillmentId="f",DocumentId="doc",DocumentNumber="N",Receiver="receiver",Actor="actor",Destination=[1],
            Lines=[new(){Company="other",DeliveryId="d",FulfillmentLineId="fl",SalesLineId="sl",Amount=2,Uom="kg"}] };
        Assert.Throws<ArgumentException>(()=>DeliveryHistoryMapper.Restore(row));row.Lines[0].Company="c";row.Destination=[];Assert.Throws<ArgumentException>(()=>DeliveryHistoryMapper.Restore(row));
    }
    [Fact] public void Plan_rehydrates_warehouse_and_cancellation_facts_without_current_capacity()
    {
        var row=new PlanReadRow { Company="c",Id="f",Number="N",Version="opaque",SalesOrderId="so",WarehouseId="new",CancelActor="a",CancelAt=DateTimeOffset.UnixEpoch,CancelReason="reason",
            Lines=[new(){Company="c",PlanId="f",Id="line",SalesLineId="sl",Amount=2,Uom="kg"}],Warehouses=[new(){Company="c",PlanId="f",Previous="old",Current="new",Actor="a",At=DateTimeOffset.UnixEpoch}] };
        var result=DeliveryHistoryMapper.RestorePlan(row);Assert.Equal("opaque",result.Version);Assert.Equal("old",Assert.Single(result.Plan.WarehouseHistory).Previous);Assert.Equal("reason",result.Plan.Cancellation!.Reason);
        row.Warehouses[0].Current="other";Assert.Throws<ArgumentException>(()=>DeliveryHistoryMapper.RestorePlan(row));row.Version="";Assert.Throws<ArgumentException>(()=>DeliveryHistoryMapper.RestorePlan(row));
    }
    [Fact] public void Departure_preserves_reservation_mapping_and_rejects_wrong_owner()
    {
        var row=new DepartureHistoryRow { Company="c",Id="d",Fulfillment="f",Line="fl",Good="g",Warehouse="w",Amount=3,Uom="kg",Actor="a",OccurredAt=DateTimeOffset.UnixEpoch,
            Consumption=[new(){Company="c",DepartureId="d",Reservation="r",Amount=2,Uom="kg"}] };
        var fact=DepartureHistoryMapper.Restore(row);Assert.Equal("r",Assert.Single(fact.Consumption).ReservationId);row.Consumption[0].Company="foreign";Assert.Throws<ArgumentException>(()=>DepartureHistoryMapper.Restore(row));Assert.Equal(2,Assert.Single(fact.Consumption).Quantity.Amount);
    }
    [Fact] public void Stored_on_hand_must_be_nonnegative_and_have_valid_ownership()
    {
        var row=new OnHandReadRow { Company="c",Warehouse="w",Good="g",Amount=2,Uom="kg" };
        Assert.Equal(2,DepartureHistoryMapper.RestoreOnHand(row).Amount);row.Amount=-1;Assert.Throws<ArgumentException>(()=>DepartureHistoryMapper.RestoreOnHand(row));
    }
    [Fact] public void Metadata_builds_without_database()
    {
        using var f=new G12DeliveryReadContext(new DbContextOptionsBuilder<G12DeliveryReadContext>().UseSqlServer().Options);
        using var i=new G12StockReadContext(new DbContextOptionsBuilder<G12StockReadContext>().UseSqlServer().Options);
        Assert.NotNull(f.Model.FindEntityType(typeof(PlanReadRow)));Assert.NotNull(f.Model.FindEntityType(typeof(DeliveryHistoryRow)));Assert.NotNull(i.Model.FindEntityType(typeof(OnHandReadRow)));
    }
    [Fact] public async Task Reader_fails_closed_for_unapproved_number_matching_and_propagates_cancellation()
    {
        using var f=new G12DeliveryReadContext(new DbContextOptionsBuilder<G12DeliveryReadContext>().UseSqlServer().Options);
        var reader=new Hamgam.Application.Fulfillment.G12DeliveryHistoryStoreReader(f);
        await Assert.ThrowsAsync<NotSupportedException>(async()=>await reader.ByNumberAsync(new("c"),new("number"),CancellationToken.None));
        using var cancellation=new CancellationTokenSource();cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async()=>await reader.ByDeliveryAsync(new("c"),new("d"),cancellation.Token));
    }
}
