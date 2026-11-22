using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Visibility;

// Sales owner snapshots are restored with the owner's decimal codec and lineage
// validation. Only a bounded batch of orders and bounded dimension map is held.
public sealed class SqlCompanyCommittedQuantityReader(SalesOrderPersistenceContext db,SqlSalesDraftStore drafts,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,ISalesDraftAuthorizer? salesRead,TimeProvider clock)
{
    private const int BatchSize=64, MaxDimensions=5000;
    private async Task<IEffectiveContext?> Authorized(CancellationToken ct) {
        if(contexts is null || visibility is null || salesRead is null)return null;
        var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null || !await visibility.CanReadManagementAsync(context,ct) || !await visibility.CanReadSalesAttentionAsync(context,ct) || !await salesRead.CanReadAsync(context,ct))return null;
        return context;
    }
    private IQueryable<SalesDraftHeader> Batch(byte[] company,string? after,int take) {
        if(after is null)return db.DraftHeaders.FromSqlInterpolated($"SELECT TOP ({take}) * FROM [sales].[SalesOrders] WHERE [Company] = {company} ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]");
        var encoded=InternalIdentityKeyV1.Encode(after);var key=encoded.AsSpan(2).ToArray();var length=encoded.Length;
        return db.DraftHeaders.FromSqlInterpolated($"SELECT TOP ({take}) * FROM [sales].[SalesOrders] WHERE [Company] = {company} AND (SUBSTRING([Id], 3, 256) > {key} OR (SUBSTRING([Id], 3, 256) = {key} AND DATALENGTH([Id]) > {length})) ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]");
    }
    private async Task<SqlSalesDraftResult> Load(CompanyId company,SalesDraftHeader header,CancellationToken ct) {
        if(header.State is <0 or >3)throw new InvalidOperationException("Unknown order state.");
        var value=await drafts.ReadSavedAsync(company,new SalesOrderId(InternalIdentityKeyV1.Decode(header.Id)),ct);
        if(value.Order is null || value.Order.Company!=company || value.Version is null || (header.State==0)!=(value.Order.Commitment is null))throw new InvalidOperationException("Incomplete Sales commitment chain.");
        return value;
    }
    public async Task<VisibilityResult> ReadAsync(CancellationToken ct=default) {
        var context=await Authorized(ct);if(context?.Company is null)return new("Unauthorized");
        try {
            var started=clock.GetUtcNow();var owner=InternalIdentityKeyV1.Encode(context.Company.Value);var totals=new Dictionary<(string Product,string Uom),decimal>();long orders=0,lines=0;string? after=null;
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            while(true) {
                var batch=await Batch(owner,after,BatchSize).AsNoTracking().ToArrayAsync(ct);if(batch.Length==0)break;
                foreach(var header in batch) {
                    var saved=await Load(context.Company,header,ct);orders++;
                    if(saved.Order!.Commitment is null)continue;
                    foreach(var line in saved.Order.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good)) {
                        if(line.Quantity.Amount<=0)throw new InvalidOperationException("Invalid committed quantity.");
                        var dimension=(line.Product.Value,line.Quantity.Uom.Value);
                        if(!totals.ContainsKey(dimension) && totals.Count>=MaxDimensions)return new("Unavailable");
                        totals.TryGetValue(dimension,out var current);totals[dimension]=checked(current+line.Quantity.Amount);lines++;
                    }
                }
                after=InternalIdentityKeyV1.Decode(batch[^1].Id);if(batch.Length<BatchSize)break;
            }
            await tx.CommitAsync(ct);
            var dimensions=totals.OrderBy(x=>x.Key.Product,StringComparer.Ordinal).ThenBy(x=>x.Key.Uom,StringComparer.Ordinal).Select(x=>new {productId=x.Key.Product,uom=x.Key.Uom,committedGood=x.Value.ToString("G29",CultureInfo.InvariantCulture)}).ToArray();
            return new("Success",new {companyId=context.Company.Value,scope="AuthorizedCompany",coverage="Partial",salesCommitmentCoverage="Complete",coveredSourceClasses=new[]{"SalesCommitmentGoodLines"},unavailableSourceClasses=new[]{"Delivery","Termination","Fulfillment","Inventory","Shipment","Workflow"},dimensions,ordersScanned=orders,committedLines=lines,readStartedAt=started,asOf=clock.GetUtcNow(),sourceReadsAtomic=true,consistency="Serializable Sales-owner snapshot; other owners are not included",constituentQuery="/candidate/visibility/management/committed-quantity/constituents",advisory=true});
        } catch(OperationCanceledException){throw;}catch(Exception){return new("Unavailable");}
    }
    public async Task<VisibilityResult> ConstituentsAsync(int limit,string? cursor,CancellationToken ct=default) {
        var context=await Authorized(ct);if(context?.Company is null)return new("Unauthorized");if(limit is <1 or >100 || !MasterCursor.TryDecode(cursor,78,context.Company,out var after))return new("InvalidInput");
        try {
            var started=clock.GetUtcNow();var owner=InternalIdentityKeyV1.Encode(context.Company.Value);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var batch=await Batch(owner,after,limit+1).AsNoTracking().ToArrayAsync(ct);var scanned=batch.Take(limit).ToArray();var items=new List<object>();
            foreach(var header in scanned) {
                var saved=await Load(context.Company,header,ct);var order=saved.Order!;if(order.Commitment is null)continue;
                foreach(var line in order.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good))items.Add(new {salesOrderId=order.Id.Value,sourceCustomerOrderId=order.Source?.Value,version=saved.Version,lineId=line.Id.Value,sourceLineId=line.SourceLineId?.Value,productId=line.Product.Value,uom=line.Quantity.Uom.Value,committedGood=line.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture)});
            }
            var next=batch.Length>limit && scanned.Length>0?MasterCursor.Encode(78,context.Company,InternalIdentityKeyV1.Decode(scanned[^1].Id)):null;await tx.CommitAsync(ct);
            return new("Success",new {items=items.ToArray(),hasMore=next is not null,nextCursor=next,scanned=scanned.Length,coverage="SalesOrderPage",readStartedAt=started,asOf=clock.GetUtcNow(),consistency="Each page is a separate Sales-owner snapshot"});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("Unavailable");}
    }
}
