using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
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
public sealed class SqlCompanyFulfillmentQuantityReader(FulfillmentDbContext db,SqlFulfillmentPlanStore plans,ISalesDraftReferenceValidator references,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,IFulfillmentProgressAuthorizer? fulfillmentRead,ISalesDraftAuthorizer? salesRead,TimeProvider clock)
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
    public async Task<VisibilityResult> ReadAsync(CancellationToken ct=default) {
        var (context,error)=await Authorize(ct);if(error is not null)return new(error);
        try {var company=context!.Company!;var owner=InternalIdentityKeyV1.Encode(company.Value);var started=clock.GetUtcNow();var totals=new Dictionary<(string Warehouse,string Product,string Uom),(decimal Planned,decimal Open)>();long count=0;string? after=null;
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var sql=tx.GetDbTransaction();await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options);await sales.Database.UseTransactionAsync(sql,ct);
            while(true){var rows=await Batch(owner,after,BatchSize).AsNoTracking().ToArrayAsync(ct);if(rows.Length==0)break;
                foreach(var row in rows){var (result,order)=await Load(company,row,sales,ct);if(result.State==FulfillmentStoredState.Cancelled)continue;var plan=result.Plan!;foreach(var line in plan.Lines){var source=order.Commitment!.Lines.Single(x=>x.Id.Value==line.SalesOrderLineId);var dimension=(plan.WarehouseId,source.Product.Value,line.Quantity.Uom.Value);if(!totals.ContainsKey(dimension) && totals.Count>=MaxDimensions)return new("Unavailable");totals.TryGetValue(dimension,out var amount);totals[dimension]=(checked(amount.Planned+line.Quantity.Amount),checked(amount.Open+(result.State is FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress?line.Quantity.Amount:0)));count++;}}
                after=InternalIdentityKeyV1.Decode(rows[^1].Id);if(rows.Length<BatchSize)break;
            }
            await tx.CommitAsync(ct);var dimensions=totals.OrderBy(x=>x.Key.Warehouse,StringComparer.Ordinal).ThenBy(x=>x.Key.Product,StringComparer.Ordinal).ThenBy(x=>x.Key.Uom,StringComparer.Ordinal).Select(x=>new {warehouseId=x.Key.Warehouse,productId=x.Key.Product,uom=x.Key.Uom,plannedAllocation=x.Value.Planned.ToString("G29",CultureInfo.InvariantCulture),openAllocation=x.Value.Open.ToString("G29",CultureInfo.InvariantCulture)}).ToArray();
            return new("Success",new {companyId=company.Value,scope="AuthorizedCompanyRecordedFulfillmentAllocations",coverage="Partial",allocationCoverage="CompleteForCurrentNonCancelledFulfillments",coveredSourceClasses=new[]{"CurrentFulfillmentAllocation","SalesCommitmentLineage"},unavailableSourceClasses=new[]{"HistoricalReplacedAllocations","PhysicalDeparture","Undeparted","Delivery","Stock"},dimensions,allocationLines=count,readStartedAt=started,asOf=clock.GetUtcNow(),sourceReadsAtomic=true,consistency="Serializable Sales and Fulfillment owner read; Inventory and Delivery are not included",constituentQuery="/candidate/visibility/management/fulfillment-quantity/constituents",advisory=true});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("Unavailable");}
    }
    public async Task<VisibilityResult> ConstituentsAsync(int limit,string? after,CancellationToken ct=default) {
        var (context,error)=await Authorize(ct);if(error is not null)return new(error);if(limit is <1 or >100)return new("InvalidInput");
        try {var company=context!.Company!;if(after is not null)_=InternalIdentityKeyV1.Encode(after);var started=clock.GetUtcNow();var owner=InternalIdentityKeyV1.Encode(company.Value);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var sql=tx.GetDbTransaction();await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options);await sales.Database.UseTransactionAsync(sql,ct);
            var rows=await Batch(owner,after,limit+1).AsNoTracking().ToArrayAsync(ct);var scanned=rows.Take(limit).ToArray();var items=new List<object>();
            foreach(var row in scanned){var (result,order)=await Load(company,row,sales,ct);if(result.State==FulfillmentStoredState.Cancelled)continue;var plan=result.Plan!;foreach(var line in plan.Lines){var source=order.Commitment!.Lines.Single(x=>x.Id.Value==line.SalesOrderLineId);items.Add(new {fulfillmentId=plan.Id.Value,salesOrderId=order.Id.Value,sourceCustomerOrderId=order.Source?.Value,fulfillmentLineId=line.Id.Value,salesOrderLineId=line.SalesOrderLineId,warehouseId=plan.WarehouseId,productId=source.Product.Value,uom=line.Quantity.Uom.Value,allocated=line.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),state=result.State.ToString(),version=result.Version});}}
            var next=rows.Length>limit && scanned.Length>0?InternalIdentityKeyV1.Decode(scanned[^1].Id):null;await tx.CommitAsync(ct);return new("Success",new {items=items.ToArray(),hasMore=next is not null,nextCursor=next,scope="FulfillmentPage",readStartedAt=started,asOf=clock.GetUtcNow(),consistency="Each page is a separate Sales and Fulfillment owner snapshot",advisory=true});
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("Unavailable");}
    }
}
