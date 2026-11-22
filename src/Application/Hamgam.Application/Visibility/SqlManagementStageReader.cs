using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;

namespace Hamgam.Application.Visibility;

// A bounded, explicitly partial projection. Every count and quantity carries its source references.
public sealed class SqlManagementStageReader(SqlSalesOrderAttentionReader orders,SqlSalesExecutionAttentionReader execution,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? authorization,TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public async Task<VisibilityResult> ReadAsync(int limit,string? cursor,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null)return new("ContextUnavailable");var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(!await authorization.CanReadManagementAsync(context,ct))return new("Unauthorized");
        if(limit is <1 or >25)return new("InvalidInput");
        var started=clock.GetUtcNow();var pageResult=await orders.ReadAsync("all",limit,cursor,ct);
        if(pageResult.Code!="Success" || pageResult.View is null)return new(pageResult.Code);
        try {
            var page=JsonSerializer.SerializeToElement(pageResult.View,Json);var sources=page.GetProperty("items").EnumerateArray().ToArray();
            var facts=new List<(string Situation,string ObjectId,string OrderId,string? CustomerId,string[] References,string[] Blockers)>();
            var quantities=new List<(string Product,string Uom,decimal Committed,decimal Delivered,decimal Terminated,decimal Remaining,decimal OpenPlanned,decimal Reserved,decimal Departed,decimal? Shipped,string Order,string Line,string? CustomerId)>();
            var unavailable=new List<object>();
            foreach(var source in sources) {
                var id=source.GetProperty("objectId").GetString()!;var stage=source.GetProperty("stage").GetString();var customer=source.GetProperty("sourceCustomerOrderId").GetString();if(stage=="draft")continue;
                var detail=await execution.ReadAsync(id,ct);
                if(detail.Code!="Success" || detail.View is null){unavailable.Add(new {salesOrderId=id,reason=detail.Code});continue;}
                var value=JsonSerializer.SerializeToElement(detail.View,Json);
                foreach(var item in value.GetProperty("items").EnumerateArray()) facts.Add((item.GetProperty("situation").GetString()!,item.GetProperty("objectId").GetString()!,id,customer,item.GetProperty("references").EnumerateArray().Select(x=>x.GetString()!).ToArray(),item.GetProperty("blockers").EnumerateArray().Select(x=>x.GetString()!).ToArray()));
                var progress=value.GetProperty("source");var fulfillments=progress.GetProperty("fulfillments").EnumerateArray().ToArray();
                foreach(var line in progress.GetProperty("lines").EnumerateArray()) {
                    decimal Number(string name)=>decimal.Parse(line.GetProperty(name).GetString()!,NumberStyles.Float,CultureInfo.InvariantCulture);
                    var lineId=line.GetProperty("lineId").GetString()!;decimal openPlanned=0,reserved=0,departed=0,shipped=0;var shipmentKnown=true;
                    foreach(var fulfillment in fulfillments) {
                        var state=fulfillment.GetProperty("state").GetString();var shipmentVisible=fulfillment.GetProperty("shipmentVisible").GetBoolean();var shipment=fulfillment.GetProperty("shipment");
                        foreach(var allocation in fulfillment.GetProperty("lines").EnumerateArray().Where(x=>x.GetProperty("salesOrderLineId").GetString()==lineId)) {
                            if(allocation.GetProperty("uom").GetString()!=line.GetProperty("uom").GetString())throw new InvalidOperationException("Unit mismatch.");
                            decimal Allocation(string name)=>decimal.Parse(allocation.GetProperty(name).GetString()!,NumberStyles.Float,CultureInfo.InvariantCulture);
                            if(state is "Planned" or "InProgress")openPlanned+=Allocation("allocated");reserved+=Allocation("reserved");departed+=Allocation("departed");
                            if(!shipmentVisible)shipmentKnown=false;else if(shipment.ValueKind==JsonValueKind.Object)shipped+=Allocation("allocated");
                        }
                    }
                    quantities.Add((line.GetProperty("productId").GetString()!,line.GetProperty("uom").GetString()!,Number("committed"),Number("delivered"),Number("terminated"),Number("remaining"),openPlanned,reserved,departed,shipmentKnown?shipped:null,id,lineId,customer));
                }
            }
            string Amount(decimal value)=>value.ToString("G29",CultureInfo.InvariantCulture);
            var categories=facts.GroupBy(x=>x.Situation,StringComparer.Ordinal).OrderBy(x=>x.Key,StringComparer.Ordinal).Select(group=>new {category=group.Key,count=group.Select(x=>(x.OrderId,x.ObjectId)).Distinct().Count(),objects=group.Select(x=>new {salesOrderId=x.OrderId,sourceCustomerOrderId=x.CustomerId,objectId=x.ObjectId,references=x.References,blockers=x.Blockers}).ToArray()}).ToArray();
            var dimensions=quantities.GroupBy(x=>(x.Product,x.Uom)).OrderBy(x=>x.Key.Product,StringComparer.Ordinal).ThenBy(x=>x.Key.Uom,StringComparer.Ordinal).Select(group=>new {productId=group.Key.Product,uom=group.Key.Uom,committed=Amount(group.Sum(x=>x.Committed)),delivered=Amount(group.Sum(x=>x.Delivered)),terminated=Amount(group.Sum(x=>x.Terminated)),remaining=Amount(group.Sum(x=>x.Remaining)),openPlanned=Amount(group.Sum(x=>x.OpenPlanned)),reserved=Amount(group.Sum(x=>x.Reserved)),departed=Amount(group.Sum(x=>x.Departed)),shipped=group.Any(x=>x.Shipped is null)?null:Amount(group.Sum(x=>x.Shipped!.Value)),objects=group.Select(x=>new {salesOrderId=x.Order,sourceCustomerOrderId=x.CustomerId,lineId=x.Line}).ToArray()}).ToArray();
            var incomplete=new List<string> { "CustomerOrders", "SalesDrafts", "InventoryStockBalances" };
            if(cursor is not null || page.GetProperty("hasMore").GetBoolean())incomplete.Add("SalesOrdersOutsidePage");
            if(unavailable.Count>0)incomplete.Add("ExecutionFactsUnavailable");
            if(quantities.Any(x=>x.Shipped is null))incomplete.Add("ShipmentVisibilityUnavailable");
            return new("Success",new {categories,dimensions,unavailable=unavailable.ToArray(),coverage="Partial",scope="OneSalesOrderPage",sourceClassesIncomplete=incomplete.ToArray(),completeCompany=false,sourceReadsAtomic=false,asOf=clock.GetUtcNow(),readStartedAt=started,freshness="LiveSourceReads",nextCursor=page.GetProperty("nextCursor"),hasMore=page.GetProperty("hasMore").GetBoolean(),scanned=page.GetProperty("scanned").GetInt32(),advisory=true});
        } catch(OperationCanceledException){throw;} catch(Exception){return new("TechnicalFailure");}
    }
}
