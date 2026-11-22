using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Visibility;

// This read uses Inventory facts only and deliberately has no Sales dependency.
public sealed class SqlWarehouseAttentionReader(InventoryDbContext db,SqlStockDepartureStore stock,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,IReservationAuthorizer? reservationRead,TimeProvider clock)
{
    public async Task<VisibilityResult> ReadAsync(string warehouse,string filter,int limit,string? after,CancellationToken ct=default)
    {
        if(contexts is null || visibility is null || reservationRead is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(!await visibility.CanReadWarehouseAttentionAsync(context,ct) || !await reservationRead.CanReadAsync(context,ct))return new("Unauthorized");
        if(string.IsNullOrWhiteSpace(warehouse) || filter is not ("all" or "no-reservable" or "reserved") || limit is <1 or >100)return new("InvalidInput");
        try {
            var owner=InternalIdentityKeyV1.Encode(context.Company.Value);var wh=InternalIdentityKeyV1.Encode(warehouse);var cursor=after is null?null:InternalIdentityKeyV1.Encode(after);var started=clock.GetUtcNow();
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var size=limit+1;
            var query=cursor is null?db.OnHand.FromSqlInterpolated($"SELECT TOP ({size}) * FROM [inventory].[OnHand] WHERE [Company]={owner} AND [Warehouse]={wh} ORDER BY SUBSTRING([Good],3,256), DATALENGTH([Good]), [Good]"):PageAfter(owner,wh,cursor,size);
            var rows=await query.AsNoTracking().ToArrayAsync(ct);var scanned=rows.Take(limit).ToArray();var items=new System.Collections.Generic.List<object>();
            foreach(var row in scanned) {
                var good=InternalIdentityKeyV1.Decode(row.Good);var value=await stock.ReadStockSituationAsync(tx.GetDbTransaction(),context.Company,warehouse,good,ct);
                if(value is null)throw new InvalidOperationException("Stock source disappeared.");
                if(filter=="no-reservable" && value.Reservable.Amount!=0 || filter=="reserved" && value.ActiveReserved.Amount<=0)continue;
                string Amount(decimal n)=>n.ToString("G29",CultureInfo.InvariantCulture);
                items.Add(new {objectType="Stock",warehouseId=warehouse,goodId=good,uom=value.OnHand.Uom.Value,onHand=Amount(value.OnHand.Amount),activeReserved=Amount(value.ActiveReserved.Amount),reservable=Amount(value.Reservable.Amount),situations=value.Reservable.Amount==0?new[]{"NoReservableBalance"}:Array.Empty<string>(),reservations=value.Reservations.Where(x=>x.Remaining.Amount>0).Select(x=>new {id=x.Id,fulfillmentId=x.Fulfillment,lineId=x.Line,remaining=Amount(x.Remaining.Amount),uom=x.Remaining.Uom.Value}).ToArray()});
            }
            var next=rows.Length>limit && scanned.Length>0?InternalIdentityKeyV1.Decode(scanned[^1].Good):null;
            await tx.CommitAsync(ct);return new("Success",new {warehouseId=warehouse,items=items.ToArray(),nextCursor=next,hasMore=next is not null,scanned=scanned.Length,coverage="WarehouseStockPage",partialVisibility=true,asOf=clock.GetUtcNow(),readStartedAt=started,freshness="LiveSourceRead",advisory=true});
        } catch(OperationCanceledException){throw;} catch(ArgumentException){return new("InvalidInput");} catch(Exception){return new("TechnicalFailure");}
    }
    private IQueryable<InventoryOnHandRow> PageAfter(byte[] company,byte[] warehouse,byte[] encoded,int limit)
    {
        var key=encoded.AsSpan(2).ToArray();var length=encoded.Length;
        return db.OnHand.FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [inventory].[OnHand] WHERE [Company]={company} AND [Warehouse]={warehouse} AND (SUBSTRING([Good],3,256)>{key} OR (SUBSTRING([Good],3,256)={key} AND DATALENGTH([Good])>{length})) ORDER BY SUBSTRING([Good],3,256), DATALENGTH([Good]), [Good]");
    }
}
