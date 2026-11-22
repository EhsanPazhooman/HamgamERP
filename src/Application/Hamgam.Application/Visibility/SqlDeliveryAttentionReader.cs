using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Visibility;

// Delivery and Inventory owner facts only; no Sales commercial information is returned.
public sealed class SqlDeliveryAttentionReader(FulfillmentDbContext db,SqlFulfillmentPlanStore plans,SqlInventoryReservationCoverage coverage,IFulfillmentDestinationCompleteness destination,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,IDeliveryHistoryAuthorizer? deliveryRead,IStockDepartureHistoryAuthorizer? departureRead,IDeliveryAuthorizer? deliveryAction,IShipmentAuthorizer? shipmentRead,TimeProvider clock)
{
    public async Task<VisibilityResult> ReadAsync(int limit,string? after,CancellationToken ct=default)
    {
        if(contexts is null || visibility is null || deliveryRead is null || departureRead is null || deliveryAction is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(!await visibility.CanReadDeliveryAttentionAsync(context,ct) || !await deliveryRead.CanReadAsync(context,ct) || !await departureRead.CanReadAsync(context,ct))return new("Unauthorized");
        if(limit is <1 or >50)return new("InvalidInput");
        try {
            var owner=InternalIdentityKeyV1.Encode(context.Company.Value);var cursor=after is null?null:InternalIdentityKeyV1.Encode(after);var start=clock.GetUtcNow();var canDeliver=await deliveryAction.CanDeliverAsync(context,ct);var canReadShipment=shipmentRead is not null && await shipmentRead.CanReadAsync(context,ct);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var sql=tx.GetDbTransaction();var size=limit+1;
            var query=cursor is null?db.Plans.FromSqlInterpolated($"SELECT TOP ({size}) * FROM [fulfillment].[Fulfillments] WHERE [Company]={owner} ORDER BY SUBSTRING([Id],3,256), DATALENGTH([Id]), [Id]"):PageAfter(owner,cursor,size);
            var rows=await query.AsNoTracking().ToArrayAsync(ct);var scanned=rows.Take(limit).ToArray();var items=new System.Collections.Generic.List<object>();
            await using var inventory=new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(sql.Connection!).Options);await inventory.Database.UseTransactionAsync(sql,ct);var departures=new SqlStockDepartureStore(inventory);
            foreach(var row in scanned) {
                var id=InternalIdentityKeyV1.Decode(row.Id);var fulfillment=new FulfillmentId(id);var read=await plans.ReadInTransactionAsync(sql,context.Company,fulfillment,ct);
                if(read.Plan is null || read.State is null || string.IsNullOrWhiteSpace(read.Version))throw new InvalidOperationException("Invalid Fulfillment source.");
                var known=await coverage.IsAuthoritativeAsync(sql,context.Company,fulfillment,ct);var facts=known?await departures.ReadFulfillmentHistoryAsync(sql,context.Company,id,ct):null;
                var lines=facts is null?null:SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(context.Company,read.Plan,facts);
                if(lines is not null && lines.Any(x=>x.Departed.Amount>x.Allocated.Amount))throw new InvalidOperationException("Departure exceeds allocation.");
                var destinationReady=read.Plan.Destination is null?false:await destination.IsCompleteAsync(read.Plan.Destination,ct);
                var complete=lines is null?(bool?)null:lines.All(x=>x.Allocated==x.Departed);
                var delivered=await db.Deliveries.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.FulfillmentId==row.Id,ct);
                var shipment=canReadShipment?await db.Shipments.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.FulfillmentId==row.Id,ct):null;
                var blockers=new[] {!canDeliver?"Unauthorized":null,read.State!=FulfillmentStoredState.InProgress?"NotInProgress":null,destinationReady!=true?"DestinationUnavailable":null,complete is null?"DepartureHistoryUnavailable":complete==false?"DepartureIncomplete":null,delivered is not null?"AlreadyDelivered":null}.Where(x=>x is not null).ToArray();
                string Amount(decimal n)=>n.ToString("G29",CultureInfo.InvariantCulture);
                var readiness=SqlOperationsAttentionReader.Readiness("SuccessfulDelivery","Fulfillment",id,canDeliver,blockers.OfType<string>().ToArray(),destinationReady is null || complete is null,clock.GetUtcNow(),new {state=read.State.ToString(),destinationReady,physicalComplete=complete,deliveryId=delivered is null?null:InternalIdentityKeyV1.Decode(delivered.Id)});
                items.Add(new {objectType="Fulfillment",objectId=id,number=read.Plan.BusinessNumber.Value,version=read.Version,state=read.State.ToString(),warehouseId=read.Plan.WarehouseId,destinationReady,physicalComplete=complete,departureHistoryKnown=known,lines=lines?.Select(x=>new {lineId=x.Id.Value,allocated=Amount(x.Allocated.Amount),departed=Amount(x.Departed.Amount),uom=x.Allocated.Uom.Value}).ToArray(),shipmentVisibility=canReadShipment?"Available":"Unavailable",shipmentId=shipment is null?null:InternalIdentityKeyV1.Decode(shipment.Id),delivery=delivered is null?null:new {id=InternalIdentityKeyV1.Decode(delivered.Id),documentId=InternalIdentityKeyV1.Decode(delivered.DocumentId),receiver=delivered.Receiver,occurredAt=delivered.OccurredAt},blockers,readiness,additionalValidationRequired=true});
            }
            var next=rows.Length>limit && scanned.Length>0?InternalIdentityKeyV1.Decode(scanned[^1].Id):null;
            await tx.CommitAsync(ct);return new("Success",new {items=items.ToArray(),nextCursor=next,hasMore=next is not null,scanned=scanned.Length,coverage="DeliveryPage",partialVisibility=true,asOf=clock.GetUtcNow(),readStartedAt=start,freshness="LiveSourceRead",advisory=true});
        } catch(OperationCanceledException){throw;} catch(ArgumentException){return new("InvalidInput");} catch(Exception){return new("TechnicalFailure");}
    }
    private IQueryable<FulfillmentPlanRow> PageAfter(byte[] company,byte[] encoded,int limit)
    {
        var key=encoded.AsSpan(2).ToArray();var length=encoded.Length;
        return db.Plans.FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [fulfillment].[Fulfillments] WHERE [Company]={company} AND (SUBSTRING([Id],3,256)>{key} OR (SUBSTRING([Id],3,256)={key} AND DATALENGTH([Id])>{length})) ORDER BY SUBSTRING([Id],3,256), DATALENGTH([Id]), [Id]");
    }
}
