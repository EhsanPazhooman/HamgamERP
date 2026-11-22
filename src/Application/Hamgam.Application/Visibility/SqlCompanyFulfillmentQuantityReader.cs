using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Inventory.Persistence;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Visibility;

// Reads current owner allocations, never a running mutable reporting total.
// Cancelled Fulfillments are excluded; open means Planned or InProgress.
public sealed class SqlCompanyFulfillmentQuantityReader(FulfillmentDbContext db,SqlFulfillmentPlanStore plans,ISalesDraftReferenceValidator references,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,IFulfillmentProgressAuthorizer? fulfillmentRead,ISalesDraftAuthorizer? salesRead,TimeProvider clock,SqlInventoryReservationCoverage? coverage=null,IStockDepartureHistoryAuthorizer? departureRead=null)
{
    private const int BatchSize=64,MaxDimensions=5000;
    private async Task<(IEffectiveContext? Context,string? Error)> Authorize(CancellationToken ct) {
        if(contexts is null || visibility is null || fulfillmentRead is null || salesRead is null)return (null,"ContextUnavailable");var c=await contexts.GetAsync(ct);
        if(c?.Company is null || c.Actor is null)return (null,"ContextUnavailable");
        if(!await visibility.CanReadManagementAsync(c,ct) || !await fulfillmentRead.CanReadAsync(c,ct) || !await salesRead.CanReadAsync(c,ct))return (null,"Unauthorized");return (c,null);
    }
    private IQueryable<FulfillmentPlanRow> Batch(byte[] owner,string? after,int take) {
        if(after is null)return db.Plans.FromSqlInterpolated($"SELECT TOP ({take}) * FROM [fulfillment].[Fulfillments] WHERE [Company]={owner} ORDER BY SUBSTRING([Id],3,256),DATALENGTH([Id]),[Id]");
        var encoded=InternalIdentityKeyV1.Encode(after);var key=encoded.AsSpan(2).ToArray();var length=encoded.Length;
        return db.Plans.FromSqlInterpolated($"SELECT TOP ({take}) * FROM [fulfillment].[Fulfillments] WHERE [Company]={owner} AND (SUBSTRING([Id],3,256)>{key} OR (SUBSTRING([Id],3,256)={key} AND DATALENGTH([Id])>{length})) ORDER BY SUBSTRING([Id],3,256),DATALENGTH([Id]),[Id]");
    }
    private async Task<(SqlPlanResult Plan,SalesOrderDraft Order)> Load(CompanyId company,FulfillmentPlanRow row,SalesOrderPersistenceContext sales,CancellationToken ct) {
        var plan=await plans.ReadInTransactionAsync(db.Database.CurrentTransaction!.GetDbTransaction(),company,new FulfillmentId(InternalIdentityKeyV1.Decode(row.Id)),ct);
        if(plan.Status!=SqlPlanStatus.Success || plan.Plan is null || plan.State is null || plan.Plan.Company!=company || string.IsNullOrEmpty(plan.Version))throw new InvalidOperationException("Invalid Fulfillment source.");
        var result=await new SqlSalesDraftStore(sales,references).ReadSavedAsync(company,new SalesOrderId(plan.Plan.SalesOrderId),ct);var order=result.Order;
        if(order?.Commitment is null || order.Company!=company)throw new InvalidOperationException("Sales commitment unavailable.");
        foreach(var line in plan.Plan.Lines){var source=order.Commitment.Lines.SingleOrDefault(x=>x.Id.Value==line.SalesOrderLineId);if(source is null || source.ProductKind!=CommittedProductKind.Good || source.Quantity.Uom!=line.Quantity.Uom || line.Quantity.Amount<=0)throw new InvalidOperationException("Invalid allocation lineage.");}
        return (plan,order);
    }
    // Do not infer an empty history for a legacy Fulfillment. The Inventory
    // coverage owner and the persisted Departure records share this read transaction.
    private async Task<IReadOnlyDictionary<string,decimal>?> Undeparted(IEffectiveContext context,SqlPlanResult result,SalesOrderDraft order,InventoryDbContext inventory,bool permitted,CancellationToken ct) {
        if(!permitted || coverage is null || result.Plan is null)return null;
        var sql=db.Database.CurrentTransaction!.GetDbTransaction();var plan=result.Plan;
        if(!await coverage.IsAuthoritativeAsync(sql,context.Company!,plan.Id,ct))return null;
        var owner=InternalIdentityKeyV1.Encode(context.Company!.Value);var fulfillment=InternalIdentityKeyV1.Encode(plan.Id.Value);
        var departures=inventory.Departures.AsNoTracking().Where(x=>x.Company==owner && x.Fulfillment==fulfillment);
        if(await departures.CountAsync(ct)>5000)return null;
        var mappings=from item in inventory.Consumptions.AsNoTracking() join departure in departures on item.DepartureId equals departure.Id select item;
        if(await mappings.CountAsync(ct)>20000)return null;
        var facts=await new SqlStockDepartureStore(inventory).ReadFulfillmentHistoryAsync(sql,context.Company,plan.Id.Value,ct);
        SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(plan,order.Commitment!.Lines,facts);
        var lines=SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(context.Company,plan,facts);
        var remaining=new Dictionary<string,decimal>(StringComparer.Ordinal);
        foreach(var line in lines){if(line.Departed.Amount<0 || line.Departed.Amount>line.Allocated.Amount)throw new InvalidOperationException("Invalid departure conservation.");remaining.Add(line.Id.Value,line.Allocated.Amount-line.Departed.Amount);}
        return remaining;
    }
    public async Task<VisibilityResult> ReadAsync(CancellationToken ct=default) {
        var (context,error)=await Authorize(ct);if(error is not null)return new(error);
        try {var company=context!.Company!;var owner=InternalIdentityKeyV1.Encode(company.Value);var started=clock.GetUtcNow();var totals=new Dictionary<(string Warehouse,string Product,string Uom),(decimal Planned,decimal Open,decimal Undeparted)>();long count=0,unavailable=0;string? after=null;var canReadDeparture=departureRead is not null && await departureRead.CanReadAsync(context,ct);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var sql=tx.GetDbTransaction();await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options);await sales.Database.UseTransactionAsync(sql,ct);await using var inventory=new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(sql.Connection!).Options);await inventory.Database.UseTransactionAsync(sql,ct);
            while(true){var rows=await Batch(owner,after,BatchSize).AsNoTracking().ToArrayAsync(ct);if(rows.Length==0)break;
                foreach(var row in rows){var (result,order)=await Load(company,row,sales,ct);if(result.State==FulfillmentStoredState.Cancelled)continue;var plan=result.Plan!;var open=result.State is FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress;IReadOnlyDictionary<string,decimal>? remaining=null;
                    if(open){remaining=await Undeparted(context,result,order,inventory,canReadDeparture,ct);if(remaining is null)unavailable++;}
                    foreach(var line in plan.Lines){var source=order.Commitment!.Lines.Single(x=>x.Id.Value==line.SalesOrderLineId);var dimension=(plan.WarehouseId,source.Product.Value,line.Quantity.Uom.Value);if(!totals.ContainsKey(dimension) && totals.Count>=MaxDimensions)return new("Unavailable");totals.TryGetValue(dimension,out var amount);totals[dimension]=(checked(amount.Planned+line.Quantity.Amount),checked(amount.Open+(open?line.Quantity.Amount:0)),checked(amount.Undeparted+(remaining is null?0:remaining[line.Id.Value])));count++;}}

                after=InternalIdentityKeyV1.Decode(rows[^1].Id);if(rows.Length<BatchSize)break;
            }
            await tx.CommitAsync(ct);var undepartedComplete=canReadDeparture && coverage is not null && unavailable==0;var dimensions=totals.OrderBy(x=>x.Key.Warehouse,StringComparer.Ordinal).ThenBy(x=>x.Key.Product,StringComparer.Ordinal).ThenBy(x=>x.Key.Uom,StringComparer.Ordinal).Select(x=>new {warehouseId=x.Key.Warehouse,productId=x.Key.Product,uom=x.Key.Uom,plannedAllocation=x.Value.Planned.ToString("G29",CultureInfo.InvariantCulture),openAllocation=x.Value.Open.ToString("G29",CultureInfo.InvariantCulture),undeparted=undepartedComplete?x.Value.Undeparted.ToString("G29",CultureInfo.InvariantCulture):null}).ToArray();
            return new("Success",new {companyId=company.Value,scope="AuthorizedCompanyRecordedFulfillmentAllocations",coverage="Partial",allocationCoverage="CompleteForCurrentNonCancelledFulfillments",undepartedCoverage=undepartedComplete?"CompleteForOpenFulfillments":"Unavailable",undepartedUnavailableFulfillments=unavailable,coveredSourceClasses=undepartedComplete?new[]{"CurrentFulfillmentAllocation","SalesCommitmentLineage","OpenFulfillmentDepartureHistory"}:new[]{"CurrentFulfillmentAllocation","SalesCommitmentLineage"},unavailableSourceClasses=undepartedComplete?new[]{"HistoricalReplacedAllocations","Delivery","Stock"}:new[]{"HistoricalReplacedAllocations","OpenFulfillmentDepartureHistory","Undeparted","Delivery","Stock"},dimensions,allocationLines=count,readStartedAt=started,asOf=clock.GetUtcNow(),sourceReadsAtomic=true,consistency="Serializable Sales, Fulfillment and, when authorized and covered, Inventory owner read; Delivery is not included",constituentQuery="/candidate/visibility/management/fulfillment-quantity/constituents",advisory=true});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("Unavailable");}
    }
    public async Task<VisibilityResult> ConstituentsAsync(int limit,string? after,CancellationToken ct=default) {
        var (context,error)=await Authorize(ct);if(error is not null)return new(error);if(limit is <1 or >100)return new("InvalidInput");
        try {var company=context!.Company!;if(after is not null)_=InternalIdentityKeyV1.Encode(after);var started=clock.GetUtcNow();var owner=InternalIdentityKeyV1.Encode(company.Value);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var sql=tx.GetDbTransaction();await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options);await sales.Database.UseTransactionAsync(sql,ct);await using var inventory=new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(sql.Connection!).Options);await inventory.Database.UseTransactionAsync(sql,ct);var canReadDeparture=departureRead is not null && await departureRead.CanReadAsync(context!,ct);
            var rows=await Batch(owner,after,limit+1).AsNoTracking().ToArrayAsync(ct);var scanned=rows.Take(limit).ToArray();var items=new List<object>();
            foreach(var row in scanned){var (result,order)=await Load(company,row,sales,ct);if(result.State==FulfillmentStoredState.Cancelled)continue;var plan=result.Plan!;var open=result.State is FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress;var remaining=open?await Undeparted(context!,result,order,inventory,canReadDeparture,ct):null;foreach(var line in plan.Lines){var source=order.Commitment!.Lines.Single(x=>x.Id.Value==line.SalesOrderLineId);items.Add(new {fulfillmentId=plan.Id.Value,salesOrderId=order.Id.Value,sourceCustomerOrderId=order.Source?.Value,fulfillmentLineId=line.Id.Value,salesOrderLineId=line.SalesOrderLineId,warehouseId=plan.WarehouseId,productId=source.Product.Value,uom=line.Quantity.Uom.Value,allocated=line.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),undeparted=remaining is null?null:remaining[line.Id.Value].ToString("G29",CultureInfo.InvariantCulture),undepartedCoverage=!open?"NotApplicable":remaining is null?"Unavailable":"Complete",state=result.State.ToString(),version=result.Version});}}

            var next=rows.Length>limit && scanned.Length>0?InternalIdentityKeyV1.Decode(scanned[^1].Id):null;await tx.CommitAsync(ct);return new("Success",new {items=items.ToArray(),hasMore=next is not null,nextCursor=next,scope="FulfillmentPage",readStartedAt=started,asOf=clock.GetUtcNow(),consistency="Each page is a separate Sales and Fulfillment owner snapshot",advisory=true});
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("Unavailable");}
    }
}
