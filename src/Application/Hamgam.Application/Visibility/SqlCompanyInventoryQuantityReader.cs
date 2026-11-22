using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Visibility;

// A live Inventory owner read; no Sales or Fulfillment quantities are inferred.
// Each stock row is uniquely owned by Company, Warehouse and Good. The owner
// validates reservation history and conservation before returning a balance.
public sealed class SqlCompanyInventoryQuantityReader(InventoryDbContext db,SqlStockDepartureStore stock,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,IReservationAuthorizer? reservations,TimeProvider clock)
{
    private const int BatchSize=64,MaxBalances=5000,MaxReservationsPerBalance=2000,MaxReservationEventsPerBalance=20000;
    private sealed record Cursor(string Company,string Warehouse,string Good);
    private async Task<(IEffectiveContext? Context,string? Error)> Authorize(CancellationToken ct) {
        if(contexts is null || visibility is null || reservations is null)return (null,"ContextUnavailable");
        var c=await contexts.GetAsync(ct);if(c?.Company is null || c.Actor is null)return (null,"ContextUnavailable");
        if(!await visibility.CanReadManagementAsync(c,ct) || !await visibility.CanReadWarehouseAttentionAsync(c,ct) || !await reservations.CanReadAsync(c,ct))return (null,"Unauthorized");
        return (c,null);
    }
    private static string EncodeCursor(CompanyId company,InventoryOnHandRow row) => Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new Cursor(company.Value,InternalIdentityKeyV1.Decode(row.Warehouse),InternalIdentityKeyV1.Decode(row.Good))));
    private static bool TryCursor(string? raw,CompanyId company,out Cursor? cursor) {
        cursor=null;if(raw is null)return true;if(raw.Length>2048)return false;
        try {var value=JsonSerializer.Deserialize<Cursor>(Convert.FromBase64String(raw));if(value is null || value.Company!=company.Value)return false;_ =InternalIdentityKeyV1.Encode(value.Warehouse);_=InternalIdentityKeyV1.Encode(value.Good);cursor=value;return true;}catch(Exception e) when(e is FormatException or JsonException or ArgumentException){return false;}
    }
    private IQueryable<InventoryOnHandRow> Batch(byte[] owner,Cursor? cursor,int take) {
        if(cursor is null)return db.OnHand.FromSqlInterpolated($"SELECT TOP ({take}) * FROM [inventory].[OnHand] WHERE [Company]={owner} ORDER BY SUBSTRING([Warehouse],3,256),DATALENGTH([Warehouse]),[Warehouse],SUBSTRING([Good],3,256),DATALENGTH([Good]),[Good]");
        var wh=InternalIdentityKeyV1.Encode(cursor.Warehouse);var good=InternalIdentityKeyV1.Encode(cursor.Good);var wk=wh.AsSpan(2).ToArray();var gk=good.AsSpan(2).ToArray();var wl=wh.Length;var gl=good.Length;
        return db.OnHand.FromSqlInterpolated($"SELECT TOP ({take}) * FROM [inventory].[OnHand] WHERE [Company]={owner} AND (SUBSTRING([Warehouse],3,256)>{wk} OR (SUBSTRING([Warehouse],3,256)={wk} AND DATALENGTH([Warehouse])>{wl}) OR (SUBSTRING([Warehouse],3,256)={wk} AND DATALENGTH([Warehouse])={wl} AND (SUBSTRING([Good],3,256)>{gk} OR (SUBSTRING([Good],3,256)={gk} AND DATALENGTH([Good])>{gl})))) ORDER BY SUBSTRING([Warehouse],3,256),DATALENGTH([Warehouse]),[Warehouse],SUBSTRING([Good],3,256),DATALENGTH([Good]),[Good]");
    }
    private async Task<InventoryStockSituation> ReadBalance(IEffectiveContext context,InventoryOnHandRow row,CancellationToken ct) {
        var owner=InternalIdentityKeyV1.Encode(context.Company!.Value);
        var scoped=db.Reservations.AsNoTracking().Where(x=>x.Company==owner && x.Warehouse==row.Warehouse && x.Good==row.Good);
        if(await scoped.CountAsync(ct)>MaxReservationsPerBalance)throw new InvalidOperationException("Reservation source exceeds bounded owner read.");
        var events=from fact in db.ReservationFacts.AsNoTracking() join reservation in scoped on fact.ReservationId equals reservation.Id select fact;
        if(await events.CountAsync(ct)>MaxReservationEventsPerBalance)throw new InvalidOperationException("Reservation history exceeds bounded owner read.");
        var value=await stock.ReadStockSituationAsync(db.Database.CurrentTransaction!.GetDbTransaction(),context.Company,InternalIdentityKeyV1.Decode(row.Warehouse),InternalIdentityKeyV1.Decode(row.Good),ct);
        return value ?? throw new InvalidOperationException("Inventory source unavailable.");
    }
    private async Task<bool> HasOrphanReservations(byte[] owner,CancellationToken ct) => await db.Reservations.AsNoTracking().AnyAsync(r=>r.Company==owner && !db.OnHand.Any(s=>s.Company==owner && s.Warehouse==r.Warehouse && s.Good==r.Good),ct);
    private static object Dimension(InventoryOnHandRow row,InventoryStockSituation value) {
        string Amount(decimal n)=>n.ToString("G29",CultureInfo.InvariantCulture);
        return new {warehouseId=InternalIdentityKeyV1.Decode(row.Warehouse),productId=InternalIdentityKeyV1.Decode(row.Good),uom=value.OnHand.Uom.Value,onHand=Amount(value.OnHand.Amount),activeReserved=Amount(value.ActiveReserved.Amount),reservable=Amount(value.Reservable.Amount)};
    }
    public async Task<VisibilityResult> ReadAsync(CancellationToken ct=default) {
        var (context,error)=await Authorize(ct);if(error is not null)return new(error);
        try {var c=context!;var company=c.Company!;var owner=InternalIdentityKeyV1.Encode(company.Value);var started=clock.GetUtcNow();var dimensions=new List<object>();Cursor? cursor=null;
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if(await HasOrphanReservations(owner,ct))return new("Unavailable");
            while(true) {var rows=await Batch(owner,cursor,BatchSize).AsNoTracking().ToArrayAsync(ct);if(rows.Length==0)break;
                foreach(var row in rows){if(dimensions.Count>=MaxBalances)return new("Unavailable");var value=await ReadBalance(c,row,ct);dimensions.Add(Dimension(row,value));}
                var last=rows[^1];cursor=new(company.Value,InternalIdentityKeyV1.Decode(last.Warehouse),InternalIdentityKeyV1.Decode(last.Good));if(rows.Length<BatchSize)break;
            }
            await tx.CommitAsync(ct);return new("Success",new {companyId=company.Value,scope="AuthorizedCompanyRecordedInventory",coverage="Partial",inventoryCoverage="CompleteForRecordedOnHandRows",coveredSourceClasses=new[]{"RecordedOnHand","ReservationHistory"},unavailableSourceClasses=new[]{"FulfillmentAllocations","PhysicalDepartureTotals","Delivery","Shipment","UnrecordedProductWarehousePairs"},dimensions=dimensions.ToArray(),readStartedAt=started,asOf=clock.GetUtcNow(),sourceReadsAtomic=true,consistency="Serializable Inventory-owner snapshot; other owners are not included",constituentQuery="/candidate/visibility/management/inventory-quantity/constituents",advisory=true});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("Unavailable");}
    }
    public async Task<VisibilityResult> ConstituentsAsync(int limit,string? after,CancellationToken ct=default) {
        var (context,error)=await Authorize(ct);if(error is not null)return new(error);var c=context!;if(limit is <1 or >100 || !TryCursor(after,c.Company!,out var cursor))return new("InvalidInput");
        try {var started=clock.GetUtcNow();var owner=InternalIdentityKeyV1.Encode(c.Company!.Value);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if(await HasOrphanReservations(owner,ct))return new("Unavailable");var rows=await Batch(owner,cursor,limit+1).AsNoTracking().ToArrayAsync(ct);var scanned=rows.Take(limit).ToArray();var items=new List<object>();
            foreach(var row in scanned){var value=await ReadBalance(c,row,ct);items.Add(new {warehouseId=InternalIdentityKeyV1.Decode(row.Warehouse),productId=InternalIdentityKeyV1.Decode(row.Good),uom=value.OnHand.Uom.Value,onHand=value.OnHand.Amount.ToString("G29",CultureInfo.InvariantCulture),activeReserved=value.ActiveReserved.Amount.ToString("G29",CultureInfo.InvariantCulture),reservable=value.Reservable.Amount.ToString("G29",CultureInfo.InvariantCulture),reservations=value.Reservations.Where(x=>x.Remaining.Amount>0).Select(x=>new {id=x.Id,fulfillmentId=x.Fulfillment,lineId=x.Line,remaining=x.Remaining.Amount.ToString("G29",CultureInfo.InvariantCulture)}).ToArray()});}
            var next=rows.Length>limit && scanned.Length>0?EncodeCursor(c.Company,scanned[^1]):null;await tx.CommitAsync(ct);
            return new("Success",new {items=items.ToArray(),hasMore=next is not null,nextCursor=next,scope="RecordedStockPage",readStartedAt=started,asOf=clock.GetUtcNow(),consistency="Each page is a separate Inventory-owner snapshot",advisory=true});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("Unavailable");}
    }
}
