using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;

namespace Hamgam.Application.Visibility;

public sealed record ExecutionAttention(string Situation,string ObjectType,string ObjectId,string[] References,string[] Blockers);

// Composes the existing authorized owner read; it never treats a projection as a command guard.
public sealed class SqlSalesExecutionAttentionReader(SqlFulfillmentProgressReader progress,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? authorization,TimeProvider clock)
{
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public async Task<VisibilityResult> ReadAsync(string id,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null)return new("ContextUnavailable");var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(!await authorization.CanReadSalesAttentionAsync(context,ct))return new("Unauthorized");
        if(string.IsNullOrWhiteSpace(id))return new("InvalidInput");
        var started=clock.GetUtcNow();var source=await progress.ReadAsync(id,ct);
        if(source.Code!="Success" || source.View is null)return new(source.Code);
        try {
            var data=JsonSerializer.SerializeToElement(source.View,Json);if(data.GetProperty("salesOrderId").GetString()!=id)throw new InvalidOperationException("Invalid source reference.");
            var lines=data.GetProperty("lines").EnumerateArray().ToArray();var fulfillments=data.GetProperty("fulfillments").EnumerateArray().ToArray();
            decimal Number(JsonElement value,string name)=>decimal.Parse(value.GetProperty(name).GetString()!,NumberStyles.Float,CultureInfo.InvariantCulture);
            var items=new List<ExecutionAttention>();void Add(string situation,string type,string objectId,string[] refs,params string[] blockers)=>items.Add(new(situation,type,objectId,refs,blockers));
            if(fulfillments.All(x=>x.GetProperty("state").GetString()=="Cancelled") && lines.Any(x=>Number(x,"remaining")>0))Add("CommittedButUnplanned","SalesOrder",id,[id]);
            if(lines.Any(x=>Number(x,"remaining")>0))Add("UnresolvedRemaining","SalesOrder",id,[id]);
            if(lines.Length>0 && lines.All(x=>Number(x,"delivered")==Number(x,"committed")))Add("FullyFulfilled","SalesOrder",id,[id]);
            else if(lines.Any(x=>Number(x,"delivered")>0))Add("PartiallyFulfilled","SalesOrder",id,[id]);
            var final=data.GetProperty("finalization");if(final.ValueKind==JsonValueKind.Object){var state=final.GetProperty("state").GetString();if(state=="Cancelled")Add("Cancelled","SalesOrder",id,[id]);if(state=="Closed"){Add("Closed","SalesOrder",id,[id]);if(lines.Any(x=>Number(x,"terminated")>0))Add("ClosedWithExplicitTermination","SalesOrder",id,[id]);}}
            var finalization=data.GetProperty("finalizationReadiness");var cancel=finalization.GetProperty("cancel");var close=finalization.GetProperty("close");
            var cancelBlockers=cancel.GetProperty("blockers").EnumerateArray().Select(x=>x.GetString()!).ToArray();var closeBlockers=close.GetProperty("blockers").EnumerateArray().Select(x=>x.GetString()!).ToArray();
            if(cancel.GetProperty("canProceed").GetBoolean())Add("CancellationReady","SalesOrder",id,[id]);else if(cancelBlockers.Length>0)Add("CancellationBlocked","SalesOrder",id,[id],cancelBlockers);
            if(close.GetProperty("canProceed").GetBoolean())Add("ClosureReady","SalesOrder",id,[id]);else if(closeBlockers.Length>0)Add("ClosureBlocked","SalesOrder",id,[id],closeBlockers);
            foreach(var fulfillment in fulfillments) {
                var fulfillmentId=fulfillment.GetProperty("id").GetString()!;var state=fulfillment.GetProperty("state").GetString();var executionLines=fulfillment.GetProperty("lines").EnumerateArray().ToArray();var open=state is "Planned" or "InProgress";
                var shipment=fulfillment.GetProperty("shipment");if(fulfillment.GetProperty("shipmentVisible").GetBoolean() && shipment.ValueKind==JsonValueKind.Object)Add("Shipped","Fulfillment",fulfillmentId,[id,fulfillmentId,shipment.GetProperty("id").GetString()!]);
                var delivery=fulfillment.GetProperty("delivery");if(delivery.ValueKind==JsonValueKind.Object)Add("SuccessfullyDelivered","Fulfillment",fulfillmentId,[id,fulfillmentId,delivery.GetProperty("id").GetString()!,delivery.GetProperty("documentId").GetString()!]);
                if(open)Add("OpenFulfillment","Fulfillment",fulfillmentId,[id,fulfillmentId]);
                if(open && executionLines.Any(x=>Number(x,"departed")>0) && executionLines.Any(x=>Number(x,"undeparted")>0))Add("PartialDeparture","Fulfillment",fulfillmentId,[id,fulfillmentId]);
                if(open && executionLines.Length>0 && executionLines.All(x=>x.GetProperty("physicalComplete").GetBoolean()) && fulfillment.GetProperty("delivery").ValueKind==JsonValueKind.Null)Add("DepartedButUndelivered","Fulfillment",fulfillmentId,[id,fulfillmentId]);
                foreach(var line in executionLines) {
                    var lineId=line.GetProperty("lineId").GetString()!;var blockers=line.GetProperty("departureReadiness").GetProperty("blockers").EnumerateArray().Select(x=>x.GetString()!).ToArray();
                    var stock=line.GetProperty("stock");if(open && stock.ValueKind==JsonValueKind.Null)Add("StockUnavailable","FulfillmentLine",lineId,[id,fulfillmentId,lineId],"StockUnavailable");
                    else if(open && stock.ValueKind==JsonValueKind.Object && Number(stock,"onHand")<Number(line,"undeparted"))Add("InsufficientStock","FulfillmentLine",lineId,[id,fulfillmentId,lineId],"InsufficientStock");
                    if(open && data.GetProperty("reservationPolicy").GetString()=="Required" && Number(line,"reserved")<Number(line,"undeparted"))Add("ReservationShortfall","FulfillmentLine",lineId,[id,fulfillmentId,lineId],"ReservationRequired");
                    if(open && blockers.Length>0)Add("DepartureBlocked","FulfillmentLine",lineId,[id,fulfillmentId,lineId],blockers);
                }
            }
            // Finalization owner facts are advisory and read under the owner's
            // transaction. An approval which depends on an unspecified reason
            // cannot be asserted satisfied or rejected by this projection.
            var asOf=clock.GetUtcNow();
            object Readiness(string action,string[] blockers) {
                var unauthorized=blockers.Contains("Unauthorized",StringComparer.Ordinal);
                var visible=unauthorized?new[]{"Unauthorized"}:blockers;
                var state=unauthorized?"Unauthorized":visible.Contains("FinalizationStorageUnavailable",StringComparer.Ordinal)?"Unavailable":visible.Any(x=>x!="ApprovalContextRequired")?"Blocked":visible.Contains("ApprovalContextRequired",StringComparer.Ordinal)?"Unknown":"Ready";
                return new {action,state,objectType="SalesOrder",objectId=id,asOf,advisory=true,blockers=visible.Select(code=>new {action,objectType="SalesOrder",objectId=id,code,correction=code switch {"OpenFulfillment"=>"ResolveOpenFulfillments","RemainingCommitment"=>"ResolveRemainingCommitment","DeliveryExists"=>"ReviewSuccessfulDeliveries","AlreadyFinal"=>"ReviewFinalization","FinalizationStorageUnavailable"=>"RestoreFinalizationEvidence","ApprovalContextRequired"=>"ReviewActionApprovalWithProposal",_=>"ObtainAuthorization"}}).ToArray()};
            }
            return new("Success",new {salesOrderId=id,items=items.ToArray(),source=data,actionReadiness=new[]{Readiness("SalesCancellation",cancelBlockers),Readiness("SalesClosure",closeBlockers)},coverage="OneSalesOrder",asOf,readStartedAt=started,freshness="LiveSourceRead",advisory=true});
        } catch(OperationCanceledException){throw;} catch(Exception){return new("TechnicalFailure");}
    }
}
