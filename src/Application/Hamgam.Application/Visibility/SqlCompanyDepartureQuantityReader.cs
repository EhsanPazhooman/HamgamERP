using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Visibility;

// Counts each immutable Inventory Departure once, never through reservation
// consumption joins. Totals are historical and separate from current stock.
public sealed class SqlCompanyDepartureQuantityReader(InventoryDbContext db,SqlStockDepartureStore stock,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,IStockDepartureHistoryAuthorizer? departures,TimeProvider clock)
{
    private const int BatchSize=64,MaxDimensions=5000,MaxMappingsPerDeparture=2000;
    private async Task<(IEffectiveContext? Context,string? Error)> Authorize(CancellationToken ct) {
        if(contexts is null || visibility is null || departures is null)return (null,"ContextUnavailable");var c=await contexts.GetAsync(ct);
        if(c?.Company is null || c.Actor is null)return (null,"ContextUnavailable");
        if(!await visibility.CanReadManagementAsync(c,ct) || !await visibility.CanReadWarehouseAttentionAsync(c,ct) || !await departures.CanReadAsync(c,ct))return (null,"Unauthorized");return (c,null);
    }
    private IQueryable<InventoryDepartureRow> Batch(byte[] owner,string? after,int take) {
        if(after is null)return db.Departures.FromSqlInterpolated($"SELECT TOP ({take}) * FROM [inventory].[StockDepartures] WHERE [Company]={owner} ORDER BY SUBSTRING([Id],3,256),DATALENGTH([Id]),[Id]");
        var encoded=InternalIdentityKeyV1.Encode(after);var key=encoded.AsSpan(2).ToArray();var length=encoded.Length;
        return db.Departures.FromSqlInterpolated($"SELECT TOP ({take}) * FROM [inventory].[StockDepartures] WHERE [Company]={owner} AND (SUBSTRING([Id],3,256)>{key} OR (SUBSTRING([Id],3,256)={key} AND DATALENGTH([Id])>{length})) ORDER BY SUBSTRING([Id],3,256),DATALENGTH([Id]),[Id]");
    }
    private async Task<StockDeparture> ReadFact(CompanyId company,InventoryDepartureRow row,CancellationToken ct) {
        if(await db.Consumptions.AsNoTracking().CountAsync(x=>x.DepartureId==row.Id,ct)>MaxMappingsPerDeparture)throw new InvalidOperationException("Departure mapping exceeds bounded owner read.");
        var id=new StockDepartureId(InternalIdentityKeyV1.Decode(row.Id));var fact=await stock.ReadInsideAsync(company,id,ct);
        if(fact is null || fact.Id!=id || fact.Company!=company || fact.Quantity.Amount<=0)throw new InvalidOperationException("Departure evidence unavailable.");return fact;
    }
    public async Task<VisibilityResult> ReadAsync(CancellationToken ct=default) {
        var (context,error)=await Authorize(ct);if(error is not null)return new(error);
        try {var company=context!.Company!;var owner=InternalIdentityKeyV1.Encode(company.Value);var started=clock.GetUtcNow();var totals=new Dictionary<(string Warehouse,string Product,string Uom),decimal>();string? after=null;long count=0;
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            while(true){var rows=await Batch(owner,after,BatchSize).AsNoTracking().ToArrayAsync(ct);if(rows.Length==0)break;
                foreach(var row in rows){var fact=await ReadFact(company,row,ct);var dimension=(fact.WarehouseId,fact.GoodId,fact.Quantity.Uom.Value);if(!totals.ContainsKey(dimension) && totals.Count>=MaxDimensions)return new("Unavailable");totals.TryGetValue(dimension,out var value);totals[dimension]=checked(value+fact.Quantity.Amount);count++;}
                after=InternalIdentityKeyV1.Decode(rows[^1].Id);if(rows.Length<BatchSize)break;
            }
            await tx.CommitAsync(ct);var dimensions=totals.OrderBy(x=>x.Key.Warehouse,StringComparer.Ordinal).ThenBy(x=>x.Key.Product,StringComparer.Ordinal).ThenBy(x=>x.Key.Uom,StringComparer.Ordinal).Select(x=>new {warehouseId=x.Key.Warehouse,productId=x.Key.Product,uom=x.Key.Uom,physicallyDeparted=x.Value.ToString("G29",CultureInfo.InvariantCulture)}).ToArray();
            return new("Success",new {companyId=company.Value,scope="AuthorizedCompanyInventoryDepartureFacts",coverage="Partial",departureCoverage="CompleteForRecordedDepartureFacts",coveredSourceClasses=new[]{"InventoryStockDeparture"},unavailableSourceClasses=new[]{"FulfillmentAllocation","Undeparted","Delivery","Shipment"},dimensions,departureCount=count,readStartedAt=started,asOf=clock.GetUtcNow(),sourceReadsAtomic=true,consistency="Serializable Inventory-owner snapshot; Fulfillment and Delivery owner evidence is not included",constituentQuery="/candidate/visibility/management/departure-quantity/constituents",advisory=true});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("Unavailable");}
    }
    public async Task<VisibilityResult> ConstituentsAsync(int limit,string? after,CancellationToken ct=default) {
        var (context,error)=await Authorize(ct);if(error is not null)return new(error);if(limit is <1 or >100)return new("InvalidInput");
        try {var company=context!.Company!;if(after is not null)_=InternalIdentityKeyV1.Encode(after);var owner=InternalIdentityKeyV1.Encode(company.Value);var started=clock.GetUtcNow();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var rows=await Batch(owner,after,limit+1).AsNoTracking().ToArrayAsync(ct);var scanned=rows.Take(limit).ToArray();var items=new List<object>();
            foreach(var row in scanned){var fact=await ReadFact(company,row,ct);items.Add(new {id=fact.Id.Value,fulfillmentId=fact.FulfillmentId,lineId=fact.LineId,warehouseId=fact.WarehouseId,productId=fact.GoodId,uom=fact.Quantity.Uom.Value,physicallyDeparted=fact.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),occurredAt=fact.OccurredAt});}
            var next=rows.Length>limit && scanned.Length>0?InternalIdentityKeyV1.Decode(scanned[^1].Id):null;await tx.CommitAsync(ct);return new("Success",new {items=items.ToArray(),hasMore=next is not null,nextCursor=next,scope="InventoryDeparturePage",readStartedAt=started,asOf=clock.GetUtcNow(),consistency="Each page is a separate Inventory-owner snapshot",advisory=true});
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("Unavailable");}
    }
}
