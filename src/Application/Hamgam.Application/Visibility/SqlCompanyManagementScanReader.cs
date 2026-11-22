using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;

namespace Hamgam.Application.Visibility;

// Bounded live scan of authorized owner pages. It never claims a complete
// company snapshot while prerequisite or stock-source coverage is missing.
public sealed class SqlCompanyManagementScanReader(SqlManagementStageReader sales,SqlSalesAttentionReader customers,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? authorization,TimeProvider clock)
{
    private const int PageSize=25,MaxScannedPerSource=1000,MaxFacts=20000,MaxDimensions=2000,ResultPageSize=25;
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private static readonly string[] AllowedCategories=["Undecided","AcceptedButUncommitted","CommittedButUnplanned","OpenFulfillment","InsufficientStock","DepartedButUndelivered","PartiallyFulfilled","FullyFulfilled","Cancelled","ClosedWithExplicitTermination","Closed","UnresolvedRemaining","PartialDeparture","ReservationShortfall","DepartureBlocked","CancellationReady","CancellationBlocked","ClosureReady","ClosureBlocked","Shipped","SuccessfullyDelivered","StockUnavailable"];
    private sealed record Reference(string Category,string ObjectType,string ObjectId,string? SalesOrderId,string? CustomerOrderId,string[] References,string[] Blockers);
    private sealed class Totals { public decimal Committed,Delivered,Terminated,Remaining,OpenPlanned,Reserved,Departed,Shipped;public bool ShipmentKnown=true; }

    public async Task<VisibilityResult> ReadAsync(string? category,int offset,int dimensionOffset,string? productFilter,string? uomFilter,int lineOffset,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null)return new("ContextUnavailable");var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(!await authorization.CanReadManagementAsync(context,ct))return new("Unauthorized");
        if(category is not null && !AllowedCategories.Contains(category,StringComparer.Ordinal) || offset<0 || offset>MaxFacts || dimensionOffset<0 || dimensionOffset>MaxDimensions || lineOffset<0 || lineOffset>MaxFacts || (productFilter is null)!=(uomFilter is null) || productFilter is not null && (string.IsNullOrWhiteSpace(productFilter) || string.IsNullOrWhiteSpace(uomFilter) || productFilter.Length>128 || uomFilter!.Length>128))return new("InvalidInput");
        var started=clock.GetUtcNow();var counts=new Dictionary<string,int>(StringComparer.Ordinal);var seen=new HashSet<(string Category,string Type,string Parent,string Id)>();
        var details=new List<Reference>();var dimensions=new Dictionary<(string Product,string Uom),Totals>();var incomplete=new HashSet<string>(StringComparer.Ordinal) {"WorkflowApplicability","InventoryStockBalances"};
        var lineDetails=new List<(string SalesOrderId,string LineId,string? CustomerOrderId)>();var lineSeen=new HashSet<(string Order,string Line)>();var lineDetailsTruncated=false;
        var unavailable=new List<object>();var salesScanned=0;var customersScanned=0;var factsTruncated=false;var dimensionsTruncated=false;var customersComplete=false;var salesComplete=false;
        string? customerFailure=null,salesFailure=null;var customerLinksIncomplete=false;
        void Add(Reference item) {
            if(!AllowedCategories.Contains(item.Category,StringComparer.Ordinal))return;
            var identity=(item.Category,item.ObjectType,item.SalesOrderId ?? "",item.ObjectId);if(seen.Contains(identity))return;
            if(seen.Count>=MaxFacts){factsTruncated=true;return;}
            seen.Add(identity);counts[item.Category]=counts.GetValueOrDefault(item.Category)+1;
            if(item.Category==category)details.Add(item);
        }
        try {
            string? customerCursor=null;
            while(customersScanned<MaxScannedPerSource) {
                var result=await customers.ReadAsync("all",PageSize,customerCursor,ct);
                if(result.Code!="Success" || result.View is null){customerFailure=result.Code;incomplete.Add("CustomerOrders:"+result.Code);break;}
                var page=JsonSerializer.SerializeToElement(result.View,Json);customersScanned+=page.GetProperty("scanned").GetInt32();
                if(page.GetProperty("partialVisibility").GetBoolean()){customerLinksIncomplete=true;incomplete.Add("CustomerOrderSalesLinks");}
                foreach(var item in page.GetProperty("items").EnumerateArray()) {
                    var id=item.GetProperty("objectId").GetString()!;var situation=item.GetProperty("situation").GetString()!;
                    var salesId=item.GetProperty("salesOrderId").GetString();var refs=item.GetProperty("sourceReferences").EnumerateArray().Select(x=>x.GetString()!).ToArray();
                    Add(new(situation,"CustomerOrder",id,salesId,id,refs,[]));
                }
                if(!page.GetProperty("hasMore").GetBoolean()){customersComplete=true;break;}
                var next=page.GetProperty("nextCursor").GetString();if(string.IsNullOrWhiteSpace(next) || next==customerCursor)throw new InvalidOperationException("Invalid customer cursor.");customerCursor=next;
            }
            if(!customersComplete)incomplete.Add("CustomerOrders");
            string? salesCursor=null;
            while(salesScanned<MaxScannedPerSource) {
                var result=await sales.ReadAsync(PageSize,salesCursor,ct);
                if(result.Code!="Success" || result.View is null){salesFailure=result.Code;incomplete.Add("SalesOrders:"+result.Code);break;}
                var page=JsonSerializer.SerializeToElement(result.View,Json);salesScanned+=page.GetProperty("scanned").GetInt32();
                foreach(var missing in page.GetProperty("unavailable").EnumerateArray()) {if(unavailable.Count<MaxScannedPerSource)unavailable.Add(new {salesOrderId=missing.GetProperty("salesOrderId").GetString(),reason=missing.GetProperty("reason").GetString()});incomplete.Add("ExecutionFacts");}
                foreach(var group in page.GetProperty("categories").EnumerateArray()) {
                    var name=group.GetProperty("category").GetString()!;
                    foreach(var item in group.GetProperty("objects").EnumerateArray().OrderBy(x=>x.GetProperty("salesOrderId").GetString(),StringComparer.Ordinal).ThenBy(x=>x.GetProperty("objectId").GetString(),StringComparer.Ordinal)) {
                        var order=item.GetProperty("salesOrderId").GetString()!;var id=item.GetProperty("objectId").GetString()!;var customer=item.GetProperty("sourceCustomerOrderId").GetString();
                        Add(new(name,"SalesExecution",id,order,customer,item.GetProperty("references").EnumerateArray().Select(x=>x.GetString()!).ToArray(),item.GetProperty("blockers").EnumerateArray().Select(x=>x.GetString()!).ToArray()));
                    }
                }
                foreach(var dimension in page.GetProperty("dimensions").EnumerateArray()) {
                    var product=dimension.GetProperty("productId").GetString()!;var uom=dimension.GetProperty("uom").GetString()!;var key=(product,uom);
                    if(product==productFilter && uom==uomFilter)foreach(var item in dimension.GetProperty("objects").EnumerateArray()) {
                        var order=item.GetProperty("salesOrderId").GetString()!;var line=item.GetProperty("lineId").GetString()!;var customer=item.GetProperty("sourceCustomerOrderId").GetString();
                        if(!lineSeen.Contains((order,line))){if(lineSeen.Count>=MaxFacts)lineDetailsTruncated=true;else{lineSeen.Add((order,line));lineDetails.Add((order,line,customer));}}
                    }
                    if(!dimensions.TryGetValue(key,out var total)){if(dimensions.Count>=MaxDimensions){dimensionsTruncated=true;continue;}dimensions[key]=total=new();}
                    decimal Number(string name)=>decimal.Parse(dimension.GetProperty(name).GetString()!,NumberStyles.Float,CultureInfo.InvariantCulture);
                    checked {total.Committed+=Number("committed");total.Delivered+=Number("delivered");total.Terminated+=Number("terminated");total.Remaining+=Number("remaining");total.OpenPlanned+=Number("openPlanned");total.Reserved+=Number("reserved");total.Departed+=Number("departed");var shipped=dimension.GetProperty("shipped");if(shipped.ValueKind==JsonValueKind.Null){total.ShipmentKnown=false;incomplete.Add("ShipmentVisibility");}else total.Shipped+=decimal.Parse(shipped.GetString()!,NumberStyles.Float,CultureInfo.InvariantCulture);}
                }
                if(!page.GetProperty("hasMore").GetBoolean()){salesComplete=true;break;}
                var next=page.GetProperty("nextCursor").GetString();if(string.IsNullOrWhiteSpace(next) || next==salesCursor)throw new InvalidOperationException("Invalid sales cursor.");salesCursor=next;
            }
            if(!salesComplete)incomplete.Add("SalesOrders");if(factsTruncated)incomplete.Add("AttentionFactsLimit");if(dimensionsTruncated)incomplete.Add("ProductUnitLimit");if(lineDetailsTruncated)incomplete.Add("DimensionDrillthroughLimit");
            string Amount(decimal value)=>value.ToString("G29",CultureInfo.InvariantCulture);
            var categoryPage=details.OrderBy(x=>x.ObjectType,StringComparer.Ordinal).ThenBy(x=>x.SalesOrderId,StringComparer.Ordinal).ThenBy(x=>x.ObjectId,StringComparer.Ordinal).Skip(offset).Take(ResultPageSize).ToArray();
            var dimensionPage=dimensions.OrderBy(x=>x.Key.Product,StringComparer.Ordinal).ThenBy(x=>x.Key.Uom,StringComparer.Ordinal).Skip(dimensionOffset).Take(ResultPageSize).Select(x=>new {productId=x.Key.Product,uom=x.Key.Uom,committed=Amount(x.Value.Committed),delivered=Amount(x.Value.Delivered),terminated=Amount(x.Value.Terminated),remaining=Amount(x.Value.Remaining),openAllocated=Amount(x.Value.OpenPlanned),reserved=Amount(x.Value.Reserved),departed=Amount(x.Value.Departed),shipped=x.Value.ShipmentKnown?Amount(x.Value.Shipped):null}).ToArray();
            var linePage=lineDetails.OrderBy(x=>x.SalesOrderId,StringComparer.Ordinal).ThenBy(x=>x.LineId,StringComparer.Ordinal).Skip(lineOffset).Take(ResultPageSize).Select(x=>new {salesOrderId=x.SalesOrderId,lineId=x.LineId,customerOrderId=x.CustomerOrderId}).ToArray();
            var finished=clock.GetUtcNow();
            var sourceCoverage=new object[] {
                new {source="CustomerOrders",authorization=customerFailure=="Unauthorized"?"Unauthorized":customerFailure is null?"Authorized":"Unknown",enumeration=customersComplete && !customerLinksIncomplete?"Complete":"Incomplete",reason=customerFailure ?? (customerLinksIncomplete?"SalesLinksUnavailable":customersComplete?null:"ScanLimit"),readStartedAt=started,asOf=finished,consistency="IndependentOwnerPages"},
                new {source="SalesOrdersAndExecution",authorization=salesFailure=="Unauthorized"?"Unauthorized":salesFailure is null?"Authorized":"Unknown",enumeration=salesComplete && unavailable.Count==0?"Complete":"Incomplete",reason=salesFailure ?? (unavailable.Count>0?"ExecutionFactsUnavailable":salesComplete?null:"ScanLimit"),readStartedAt=started,asOf=finished,consistency="IndependentOwnerPages"},
                new {source="Shipment",authorization=incomplete.Contains("ShipmentVisibility")?"Unavailable":"NotEstablished",enumeration="Incomplete",reason="SourceCoverageNotEstablished",readStartedAt=started,asOf=finished,consistency="IndependentOwnerPages"},
                new {source="WorkflowApplicability",authorization="NotEstablished",enumeration="Incomplete",reason="NotEnumerated",readStartedAt=started,asOf=finished,consistency="Unavailable"},
                new {source="InventoryStockBalances",authorization="NotEstablished",enumeration="Incomplete",reason="NotEnumerated",readStartedAt=started,asOf=finished,consistency="Unavailable"}
            };
            return new("Success",new {coverage="Partial",scope="BoundedAuthorizedCompanyScan",completeCompany=false,sourceReadsAtomic=false,readStartedAt=started,asOf=finished,freshness="LiveSourceReads",sourceCoverage,customerOrders=new {scanned=customersScanned,enumerationComplete=customersComplete},salesOrders=new {scanned=salesScanned,enumerationComplete=salesComplete},sourceClassesIncomplete=incomplete.Order(StringComparer.Ordinal).ToArray(),unavailable=unavailable.ToArray(),categories=counts.OrderBy(x=>x.Key,StringComparer.Ordinal).Select(x=>new {category=x.Key,count=x.Value}).ToArray(),category,offset,items=categoryPage,nextOffset=category is not null && offset+categoryPage.Length<details.Count?offset+categoryPage.Length:(int?)null,dimensions=dimensionPage,dimensionOffset,nextDimensionOffset=dimensionOffset+dimensionPage.Length<dimensions.Count?dimensionOffset+dimensionPage.Length:(int?)null,product=productFilter,uom=uomFilter,lineOffset,lineItems=linePage,nextLineOffset=productFilter is not null && lineOffset+linePage.Length<lineDetails.Count?lineOffset+linePage.Length:(int?)null,advisory=true});
        } catch(OperationCanceledException){throw;} catch(Exception){return new("TechnicalFailure");}
    }
}
