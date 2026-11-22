using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using Hamgam.Application.Fulfillment;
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
public sealed class SqlCompanyCommittedQuantityReader(SalesOrderPersistenceContext db,SqlSalesDraftStore drafts,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,ISalesDraftAuthorizer? salesRead,TimeProvider clock,SqlFulfillmentProgressReader? execution=null)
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
    private sealed record ExecutionLine(string Line,string Product,string Uom,decimal Committed,decimal Delivered,decimal Terminated,decimal Remaining,string[] Fulfillments,string[] Deliveries,string[] Documents,string[] Terminations);
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private async Task<IReadOnlyDictionary<string,ExecutionLine>?> ReadExecution(SalesOrderDraft order,CancellationToken ct) {
        if(execution is null)return null;
        var response=await execution.ReadAsync(order.Id.Value,ct);if(response.Code!="Success" || response.View is null)return null;
        var view=JsonSerializer.SerializeToElement(response.View,Json);if(view.GetProperty("salesOrderId").GetString()!=order.Id.Value)return null;
        var goods=order.Commitment!.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good).ToArray();
        var values=new Dictionary<string,ExecutionLine>(StringComparer.Ordinal);
        foreach(var item in view.GetProperty("lines").EnumerateArray()) {
            string Text(string key)=>item.GetProperty(key).GetString() ?? throw new InvalidOperationException("Missing execution quantity.");
            decimal Amount(string key)=>decimal.Parse(Text(key),NumberStyles.Float,CultureInfo.InvariantCulture);
            var lineId=Text("lineId");
            var related=view.GetProperty("fulfillments").EnumerateArray().Where(f=>f.GetProperty("lines").EnumerateArray().Any(l=>l.GetProperty("salesOrderLineId").GetString()==lineId)).ToArray();
            var delivery=related.Where(f=>f.GetProperty("delivery").ValueKind==JsonValueKind.Object).Select(f=>f.GetProperty("delivery")).ToArray();
            var terminations=view.GetProperty("terminationHistory").EnumerateArray().Where(t=>t.GetProperty("lineId").GetString()==lineId).Select(t=>t.GetProperty("id").GetString() ?? throw new InvalidOperationException("Missing termination reference.")).ToArray();
            var line=new ExecutionLine(lineId,Text("productId"),Text("uom"),Amount("committed"),Amount("delivered"),Amount("terminated"),Amount("remaining"),related.Select(f=>f.GetProperty("id").GetString() ?? throw new InvalidOperationException("Missing fulfillment reference.")).ToArray(),delivery.Select(d=>d.GetProperty("id").GetString() ?? throw new InvalidOperationException("Missing delivery reference.")).ToArray(),delivery.Select(d=>d.GetProperty("documentId").GetString() ?? throw new InvalidOperationException("Missing document reference.")).ToArray(),terminations);
            var source=goods.SingleOrDefault(x=>x.Id.Value==line.Line);
            if(source is null || source.Product.Value!=line.Product || source.Quantity.Uom.Value!=line.Uom || source.Quantity.Amount!=line.Committed || line.Delivered<0 || line.Terminated<0 || line.Remaining<0 || checked(line.Delivered+line.Terminated+line.Remaining)!=line.Committed || !values.TryAdd(line.Line,line))throw new InvalidOperationException("Inconsistent execution coverage.");
        }
        return values.Count==goods.Length?values:null;
    }
    private sealed class Totals { public decimal Committed;public decimal Delivered;public decimal Terminated;public decimal Remaining; }
    public async Task<VisibilityResult> ReadAsync(CancellationToken ct=default) {
        var context=await Authorized(ct);if(context?.Company is null)return new("Unauthorized");
        try {
            var started=clock.GetUtcNow();var owner=InternalIdentityKeyV1.Encode(context.Company.Value);var totals=new Dictionary<(string Product,string Uom),Totals>();long orders=0,lines=0,unavailableOrders=0;string? after=null;
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            while(true) {
                var batch=await Batch(owner,after,BatchSize).AsNoTracking().ToArrayAsync(ct);if(batch.Length==0)break;
                foreach(var header in batch) {
                    var saved=await Load(context.Company,header,ct);orders++;
                    if(saved.Order!.Commitment is null)continue;
                    var goods=saved.Order.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good).ToArray();
                    IReadOnlyDictionary<string,ExecutionLine>? facts=null;
                    if(goods.Length>0) {try{facts=await ReadExecution(saved.Order,ct);}catch(OperationCanceledException){throw;}catch{facts=null;}if(facts is null)unavailableOrders++;}
                    foreach(var line in goods) {
                        if(line.Quantity.Amount<=0)throw new InvalidOperationException("Invalid committed quantity.");
                        var dimension=(line.Product.Value,line.Quantity.Uom.Value);
                        if(!totals.TryGetValue(dimension,out var total)){if(totals.Count>=MaxDimensions)return new("Unavailable");total=new Totals();totals.Add(dimension,total);}
                        total.Committed=checked(total.Committed+line.Quantity.Amount);
                        if(facts is not null){var fact=facts[line.Id.Value];total.Delivered=checked(total.Delivered+fact.Delivered);total.Terminated=checked(total.Terminated+fact.Terminated);total.Remaining=checked(total.Remaining+fact.Remaining);}
                        lines++;
                    }
                }
                after=InternalIdentityKeyV1.Decode(batch[^1].Id);if(batch.Length<BatchSize)break;
            }
            await tx.CommitAsync(ct);
            string Amount(decimal value)=>value.ToString("G29",CultureInfo.InvariantCulture);
            // A zero-line scan does not itself establish access to the execution owners.
            var executionComplete=execution is not null && lines>0 && unavailableOrders==0;
            var dimensions=totals.OrderBy(x=>x.Key.Product,StringComparer.Ordinal).ThenBy(x=>x.Key.Uom,StringComparer.Ordinal).Select(x=>new {productId=x.Key.Product,uom=x.Key.Uom,committedGood=Amount(x.Value.Committed),successfullyDeliveredGood=executionComplete?Amount(x.Value.Delivered):null,explicitlyTerminatedGood=executionComplete?Amount(x.Value.Terminated):null,remainingExecutableGood=executionComplete?Amount(x.Value.Remaining):null}).ToArray();
            return new("Success",new {companyId=context.Company.Value,scope="AuthorizedCompany",coverage="Partial",salesCommitmentCoverage="Complete",salesExecutionCoverage=executionComplete?"Complete":"Unavailable",executionUnavailableOrders=unavailableOrders,coveredSourceClasses=executionComplete?new[]{"SalesCommitmentGoodLines","SuccessfulDelivery","ExplicitTermination"}:new[]{"SalesCommitmentGoodLines"},unavailableSourceClasses=executionComplete?new[]{"FulfillmentQuantities","Inventory","Shipment","Workflow"}:new[]{"SuccessfulDelivery","ExplicitTermination","FulfillmentQuantities","Inventory","Shipment","Workflow"},dimensions,ordersScanned=orders,committedLines=lines,readStartedAt=started,asOf=clock.GetUtcNow(),sourceReadsAtomic=false,consistency="Sales snapshot and execution facts are separate owner reads; not a cross-owner atomic snapshot",constituentQuery="/candidate/visibility/management/committed-quantity/constituents",advisory=true});
        } catch(OperationCanceledException){throw;}catch(Exception){return new("Unavailable");}
    }
    public async Task<VisibilityResult> ConstituentsAsync(int limit,string? cursor,CancellationToken ct=default) {
        var context=await Authorized(ct);if(context?.Company is null)return new("Unauthorized");if(limit is <1 or >100 || !MasterCursor.TryDecode(cursor,78,context.Company,out var after))return new("InvalidInput");
        try {
            var started=clock.GetUtcNow();var owner=InternalIdentityKeyV1.Encode(context.Company.Value);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var batch=await Batch(owner,after,limit+1).AsNoTracking().ToArrayAsync(ct);var scanned=batch.Take(limit).ToArray();var items=new List<object>();
            foreach(var header in scanned) {
                var saved=await Load(context.Company,header,ct);var order=saved.Order!;if(order.Commitment is null)continue;
                IReadOnlyDictionary<string,ExecutionLine>? facts=null;try{facts=await ReadExecution(order,ct);}catch(OperationCanceledException){throw;}catch{facts=null;}
                foreach(var line in order.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good)){var fact=facts is null?null:facts[line.Id.Value];items.Add(new {salesOrderId=order.Id.Value,sourceCustomerOrderId=order.Source?.Value,version=saved.Version,lineId=line.Id.Value,sourceLineId=line.SourceLineId?.Value,productId=line.Product.Value,uom=line.Quantity.Uom.Value,committedGood=line.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),successfullyDeliveredGood=fact?.Delivered.ToString("G29",CultureInfo.InvariantCulture),explicitlyTerminatedGood=fact?.Terminated.ToString("G29",CultureInfo.InvariantCulture),remainingExecutableGood=fact?.Remaining.ToString("G29",CultureInfo.InvariantCulture),executionCoverage=fact is null?"Unavailable":"Complete",fulfillmentIds=fact?.Fulfillments,deliveryIds=fact?.Deliveries,documentIds=fact?.Documents,terminationIds=fact?.Terminations});}
            }
            var next=batch.Length>limit && scanned.Length>0?MasterCursor.Encode(78,context.Company,InternalIdentityKeyV1.Decode(scanned[^1].Id)):null;await tx.CommitAsync(ct);
            return new("Success",new {items=items.ToArray(),hasMore=next is not null,nextCursor=next,scanned=scanned.Length,coverage="SalesOrderPage",readStartedAt=started,asOf=clock.GetUtcNow(),consistency="Each page and execution read is a separate owner snapshot"});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("Unavailable");}
    }
}
