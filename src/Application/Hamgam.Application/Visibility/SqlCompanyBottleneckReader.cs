using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;

namespace Hamgam.Application.Visibility;

// Counts are derived on demand from owner pages. No Company graph or manually
// maintained lifecycle status is persisted. Each page is a separate owner read.
public sealed class SqlCompanyBottleneckReader(SqlSalesAttentionReader customers,SqlSalesOrderAttentionReader sales,SqlSalesExecutionAttentionReader execution,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? authorization,TimeProvider clock)
{
    private const int PageSize=25;
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    private static readonly string[] CustomerCategories=["Undecided","AcceptedButUncommitted"];
    private static readonly string[] SalesCategories=["CommittedButUnplanned","OpenFulfillment","PlannedWithInsufficientStock","DepartedButUndelivered","PartiallyFulfilled","FullyFulfilled","Cancelled","ClosedWithExplicitTermination"];
    private sealed record Item(string Category,string ObjectType,string ObjectId,string? SalesOrderId,string? CustomerOrderId,string[] References,string[] Blockers,string[] DocumentIds);
    private async Task<string?> Access(CancellationToken ct) {
        if(contexts is null || authorization is null)return "ContextUnavailable";var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null)return "ContextUnavailable";
        return await authorization.CanReadManagementAsync(context,ct)?null:"Unauthorized";
    }
    private async Task<(List<Item> Items,bool Available,bool StockAvailable)> SalesPage(JsonElement page,CancellationToken ct) {
        var result=new List<Item>();var available=true;var stockAvailable=true;
        foreach(var order in page.GetProperty("items").EnumerateArray()) {
            if(order.GetProperty("stage").GetString()=="draft")continue;
            var id=order.GetProperty("objectId").GetString()!;var customer=order.GetProperty("sourceCustomerOrderId").GetString();
            var read=await execution.ReadAsync(id,ct);if(read.Code!="Success" || read.View is null){available=false;continue;}
            var detail=JsonSerializer.SerializeToElement(read.View,Json);var source=detail.GetProperty("source");
            var fulfillments=source.GetProperty("fulfillments").EnumerateArray().ToArray();
            var documents=fulfillments.Where(f=>f.GetProperty("delivery").ValueKind==JsonValueKind.Object).Select(f=>f.GetProperty("delivery").GetProperty("documentId").GetString()!).Where(x=>!string.IsNullOrEmpty(x)).Distinct(StringComparer.Ordinal).ToArray();
            var seen=new HashSet<(string,string)>() ;
            foreach(var fact in detail.GetProperty("items").EnumerateArray()) {
                var category=fact.GetProperty("situation").GetString()!;var type=fact.GetProperty("objectType").GetString()!;var objectId=fact.GetProperty("objectId").GetString()!;
                var refs=fact.GetProperty("references").EnumerateArray().Select(x=>x.GetString()!).ToArray();var blockers=fact.GetProperty("blockers").EnumerateArray().Select(x=>x.GetString()!).ToArray();
                if(category=="StockUnavailable" && refs.Length>=2 && fulfillments.Any(f=>f.GetProperty("id").GetString()==refs[1] && f.GetProperty("state").GetString()=="Planned"))stockAvailable=false;
                if(category=="InsufficientStock" && refs.Length>=2 && fulfillments.Any(f=>f.GetProperty("id").GetString()==refs[1] && f.GetProperty("state").GetString()=="Planned")) {category="PlannedWithInsufficientStock";type="Fulfillment";objectId=refs[1];}
                if(!SalesCategories.Contains(category,StringComparer.Ordinal) || !seen.Add((category,objectId)))continue;
                var relatedDocuments=type=="Fulfillment" ? fulfillments.Where(f=>f.GetProperty("id").GetString()==objectId && f.GetProperty("delivery").ValueKind==JsonValueKind.Object).Select(f=>f.GetProperty("delivery").GetProperty("documentId").GetString()!).Where(x=>!string.IsNullOrEmpty(x)).ToArray() : documents;
                result.Add(new(category,type,objectId,id,customer,refs,blockers,relatedDocuments));
            }
        }
        return (result,available,stockAvailable);
    }
    private static List<Item> CustomerPage(JsonElement page) => page.GetProperty("items").EnumerateArray().Select(x=>new Item(x.GetProperty("situation").GetString()!,"CustomerOrder",x.GetProperty("objectId").GetString()!,x.GetProperty("salesOrderId").GetString(),x.GetProperty("objectId").GetString()!,x.GetProperty("sourceReferences").EnumerateArray().Select(r=>r.GetString()!).ToArray(),[],[])).Where(x=>CustomerCategories.Contains(x.Category,StringComparer.Ordinal)).ToList();
    public async Task<VisibilityResult> ReadAsync(CancellationToken ct=default) {
        var error=await Access(ct);if(error is not null)return new(error);var started=clock.GetUtcNow();var counts=CustomerCategories.Concat(SalesCategories).ToDictionary(x=>x,_=>0L,StringComparer.Ordinal);bool customerComplete=false,salesComplete=false,customerLinks=true;string? customerError=null,salesError=null;
        try {
            string? cursor=null;
            while(true){var read=await customers.ReadAsync("all",PageSize,cursor,ct);if(read.Code!="Success" || read.View is null){customerError=read.Code;break;}
                var page=JsonSerializer.SerializeToElement(read.View,Json);customerLinks &= !page.GetProperty("partialVisibility").GetBoolean();foreach(var item in CustomerPage(page))counts[item.Category]=checked(counts[item.Category]+1);
                if(!page.GetProperty("hasMore").GetBoolean()){customerComplete=true;break;}var next=page.GetProperty("nextCursor").GetString();if(string.IsNullOrEmpty(next) || next==cursor)throw new InvalidOperationException("Invalid customer cursor.");cursor=next;
            }
            cursor=null;bool salesEvidence=true,stockEvidence=true;
            while(true){var read=await sales.ReadAsync("all",PageSize,cursor,ct);if(read.Code!="Success" || read.View is null){salesError=read.Code;break;}
                var page=JsonSerializer.SerializeToElement(read.View,Json);var facts=await SalesPage(page,ct);salesEvidence &= facts.Available;stockEvidence &= facts.StockAvailable;foreach(var item in facts.Items)counts[item.Category]=checked(counts[item.Category]+1);
                if(!page.GetProperty("hasMore").GetBoolean()){salesComplete=salesEvidence;break;}var next=page.GetProperty("nextCursor").GetString();if(string.IsNullOrEmpty(next) || next==cursor)throw new InvalidOperationException("Invalid sales cursor.");cursor=next;
            }
            var categories=counts.Select(x=>{var isCustomer=CustomerCategories.Contains(x.Key,StringComparer.Ordinal);var complete=isCustomer?customerComplete && (x.Key!="AcceptedButUncommitted" || customerLinks):salesComplete && (x.Key!="PlannedWithInsufficientStock" || stockEvidence);return new {category=x.Key,count=complete?(long?)x.Value:null,coverage=complete?"CompleteForEnumeratedOwnerPages":"Unavailable",source=isCustomer?"CustomerOrders":"SalesExecution"};}).ToArray();
            return new("Success",new {coverage="Partial",scope="AuthorizedCompany",categories,customerSource=customerComplete?(customerLinks?"Complete":"Partial"):(customerError ?? "Unavailable"),salesSource=salesComplete?"Complete":(salesError ?? "ExecutionEvidenceUnavailable"),readStartedAt=started,asOf=clock.GetUtcNow(),sourceReadsAtomic=false,consistency="Independent live owner pages; counts are not a single atomic Company snapshot",advisory=true});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("Unavailable");}
    }
    public async Task<VisibilityResult> ConstituentsAsync(string? category,int limit,string? cursor,CancellationToken ct=default) {
        var error=await Access(ct);if(error is not null)return new(error);if(category is null || !CustomerCategories.Concat(SalesCategories).Contains(category,StringComparer.Ordinal) || limit is <1 or >25)return new("InvalidInput");
        try {
            var started=clock.GetUtcNow();var isCustomer=CustomerCategories.Contains(category,StringComparer.Ordinal);
            var read=isCustomer?await customers.ReadAsync("all",limit,cursor,ct):await sales.ReadAsync("all",limit,cursor,ct);if(read.Code!="Success" || read.View is null)return new(read.Code);
            var page=JsonSerializer.SerializeToElement(read.View,Json);List<Item> values;bool available;
            if(isCustomer){values=CustomerPage(page);available=category!="AcceptedButUncommitted" || !page.GetProperty("partialVisibility").GetBoolean();}
            else {var source=await SalesPage(page,ct);values=source.Items;available=source.Available && (category!="PlannedWithInsufficientStock" || source.StockAvailable);}
            // A page with unavailable owner evidence must not be presented as a
            // complete page, including when it has no matching visible items.
            return new("Success",new {category,items=values.Where(x=>x.Category==category).ToArray(),coverage=available?"CompleteForScannedPage":"Partial",hasMore=page.GetProperty("hasMore").GetBoolean(),nextCursor=page.GetProperty("nextCursor").GetString(),scanned=page.GetProperty("scanned").GetInt32(),readStartedAt=started,asOf=clock.GetUtcNow(),sourceReadsAtomic=false,consistency="Each page is a separate owner read",advisory=true});
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("Unavailable");}
    }
}
