using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Visibility;

// Owner-scoped object counts only. Shipment and successful Delivery are
// independently authorized facts and never inferred from fulfillment state.
public sealed class SqlFulfillmentManagementAggregateReader(FulfillmentDbContext db,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,IFulfillmentProgressAuthorizer? progress,IDeliveryHistoryAuthorizer? deliveries,IShipmentAuthorizer? shipments,TimeProvider clock)
{
    private async Task<(IEffectiveContext? Context,string? Error)> Authorize(CancellationToken ct)
    {
        if(contexts is null || visibility is null || progress is null)return (null,"ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return (null,"ContextUnavailable");
        if(!await visibility.CanReadManagementAsync(context,ct) || !await progress.CanReadAsync(context,ct))return (null,"Unauthorized");
        return (context,null);
    }
    public async Task<VisibilityResult> ReadAsync(CancellationToken ct=default)
    {
        var (context,error)=await Authorize(ct);if(error is not null)return new(error);
        var started=clock.GetUtcNow();var canDeliver=deliveries is not null && await deliveries.CanReadAsync(context!,ct);var canShip=shipments is not null && await shipments.CanReadAsync(context!,ct);
        try {
            var company=InternalIdentityKeyV1.Encode(context!.Company!.Value);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var grouped=await db.Plans.AsNoTracking().Where(x=>x.Company==company).GroupBy(x=>x.State).Select(x=>new {State=x.Key,Count=x.LongCount()}).ToArrayAsync(ct);
            if(grouped.Any(x=>x.State<0 || x.State>3))throw new InvalidOperationException("Unknown fulfillment state.");
            long? deliveryCount=canDeliver?await db.Deliveries.AsNoTracking().LongCountAsync(x=>x.Company==company,ct):null;
            long? shipmentCount=canShip?await db.Shipments.AsNoTracking().LongCountAsync(x=>x.Company==company,ct):null;
            await tx.CommitAsync(ct);long Count(FulfillmentStoredState state)=>grouped.SingleOrDefault(x=>x.State==(int)state)?.Count ?? 0;
            return new("Success",new {coverage=canDeliver && canShip?"Complete":"Partial",scope="AuthorizedCompanyFulfillmentObjects",readStartedAt=started,asOf=clock.GetUtcNow(),sourceReadsAtomic=true,planned=Count(FulfillmentStoredState.Planned),inProgress=Count(FulfillmentStoredState.InProgress),completed=Count(FulfillmentStoredState.Completed),cancelled=Count(FulfillmentStoredState.Cancelled),successfulDeliveryFacts=deliveryCount,actualShipmentFacts=shipmentCount,deliveryCoverage=canDeliver?"Complete":"Unauthorized",shipmentCoverage=canShip?"Complete":"Unauthorized",advisory=true});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("TechnicalFailure");}
    }
    public async Task<VisibilityResult> DrillThroughAsync(string stage,int limit,string? after,CancellationToken ct=default)
    {
        var (context,error)=await Authorize(ct);if(error is not null)return new(error);
        var state=stage switch {"Planned"=>0,"InProgress"=>1,"Completed"=>2,"Cancelled"=>3,_=>-1};if(state<0 || limit is <1 or >50)return new("InvalidInput");
        var canDeliver=deliveries is not null && await deliveries.CanReadAsync(context!,ct);var canShip=shipments is not null && await shipments.CanReadAsync(context!,ct);
        try {
            var company=InternalIdentityKeyV1.Encode(context!.Company!.Value);var cursor=after is null?null:InternalIdentityKeyV1.Encode(after);var started=clock.GetUtcNow();var size=limit+1;
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var query=cursor is null?db.Plans.FromSqlInterpolated($"SELECT TOP ({size}) * FROM [fulfillment].[Fulfillments] WHERE [Company]={company} AND [State]={state} ORDER BY SUBSTRING([Id],3,256),DATALENGTH([Id]),[Id]"):PageAfter(company,cursor,state,size);
            var rows=await query.AsNoTracking().ToArrayAsync(ct);var items=new System.Collections.Generic.List<object>();
            foreach(var row in rows.Take(limit)) {
                var delivery=canDeliver?await db.Deliveries.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.FulfillmentId==row.Id,ct):null;
                var shipment=canShip?await db.Shipments.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.FulfillmentId==row.Id,ct):null;
                items.Add(new {id=InternalIdentityKeyV1.Decode(row.Id),number=row.Number,salesOrderId=InternalIdentityKeyV1.Decode(row.SalesOrderId),warehouseId=InternalIdentityKeyV1.Decode(row.WarehouseId),version=Convert.ToBase64String(row.Version),state=stage,deliveryCoverage=canDeliver?"Available":"Unauthorized",deliveryId=delivery is null?null:InternalIdentityKeyV1.Decode(delivery.Id),documentId=delivery is null?null:InternalIdentityKeyV1.Decode(delivery.DocumentId),shipmentCoverage=canShip?"Available":"Unauthorized",shipmentId=shipment is null?null:InternalIdentityKeyV1.Decode(shipment.Id)});
            }
            var next=rows.Length>limit?InternalIdentityKeyV1.Decode(rows[limit-1].Id):null;await tx.CommitAsync(ct);
            return new("Success",new {items=items.ToArray(),nextCursor=next,hasMore=next is not null,readStartedAt=started,asOf=clock.GetUtcNow(),sourceReadsAtomic=true,scope="AuthorizedCompanyFulfillmentStagePage",advisory=true});
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("TechnicalFailure");}
    }
    private IQueryable<FulfillmentPlanRow> PageAfter(byte[] company,byte[] encoded,int state,int limit)
    {
        var key=encoded.AsSpan(2).ToArray();var length=encoded.Length;
        return db.Plans.FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [fulfillment].[Fulfillments] WHERE [Company]={company} AND [State]={state} AND (SUBSTRING([Id],3,256)>{key} OR (SUBSTRING([Id],3,256)={key} AND DATALENGTH([Id])>{length})) ORDER BY SUBSTRING([Id],3,256),DATALENGTH([Id]),[Id]");
    }
}
