using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Fulfillment;

public sealed record SqlFulfillmentProgressResult(string Code,object? View=null);
// This read does not certify absent legacy facts: both Sales termination and
// Inventory coverage owners must establish completeness within the transaction.
public sealed class SqlFulfillmentProgressReader(FulfillmentDbContext db,SqlFulfillmentPlanStore plans,ISalesDraftReferenceValidator references,ISalesTerminationCoverageReader terminations,SqlInventoryReservationCoverage inventoryCoverage,SqlCheckpointReservationPolicy policyReader,SqlCheckpointApprovalPolicy approvalPolicy,IFulfillmentDestinationCompleteness destinationCompleteness,IDepartureAuthorizer departureActions,IDeliveryAuthorizer deliveryActions,IShipmentAuthorizer shipmentAuthorization,ISalesFinalizationAuthorizer salesFinalization,IEffectiveContextAccessor? contexts,ISalesDraftAuthorizer? salesAuthorization,IStockDepartureHistoryAuthorizer? departuresAuthorization,IReservationAuthorizer? reservationAuthorization,IDeliveryHistoryAuthorizer? deliveryAuthorization)
{
    public async Task<SqlFulfillmentProgressResult> ReadAsync(string salesOrderId,CancellationToken ct=default)
    {
        if(contexts is null || salesAuthorization is null || departuresAuthorization is null || reservationAuthorization is null || deliveryAuthorization is null) return new("ContextUnavailable");
        try {
            var context=await contexts.GetAsync(ct);
            if(context?.Company is null || context.Actor is null) return new("ContextUnavailable");
            if(!await salesAuthorization.CanReadAsync(context,ct) || !await departuresAuthorization.CanReadAsync(context,ct) || !await reservationAuthorization.CanReadAsync(context,ct) || !await deliveryAuthorization.CanReadAsync(context,ct)) return new("Unauthorized");
            var sourceId=new SalesOrderId(salesOrderId);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); var sql=tx.GetDbTransaction();
            var snapshots=await plans.ReadSourceSnapshotAsync(sql,context.Company,salesOrderId,ct);
            await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options);
            await sales.Database.UseTransactionAsync(sql,ct);
            var saved=await new SqlSalesDraftStore(sales,references).ReadSavedAsync(context.Company,sourceId,ct);
            var order=saved.Order; if(order?.Commitment is null) return new("NotFound");
            if(string.IsNullOrWhiteSpace(saved.Version)) return new("TechnicalFailure");
            var terminated=await terminations.ReadAsync(sql,order,ct); if(terminated is null) return new("TechnicalFailure");
            if(terminations is not SqlCheckpointTerminationCoverageReader historyReader) return new("TechnicalFailure");
            var terminationHistory=await historyReader.ReadHistoryAsync(sql,order,ct); if(terminationHistory is null) return new("TechnicalFailure");
            var finalizationAvailable=await historyReader.IsFinalizationAvailableAsync(sql,ct);
            var committed=order.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good).ToArray();
            if(terminated.Count!=committed.Length || committed.Any(x=>!terminated.ContainsKey(x.Id.Value))) return new("TechnicalFailure");
            var policy=await policyReader.ReadAsync(sql,context.Company,ct); if(policy is null) return new("TechnicalFailure");
            var canDepart=await departureActions.CanDepartAsync(context,ct); var canDeliver=await deliveryActions.CanDeliverAsync(context,ct);
            var canCancelSales=await salesFinalization.CanCancelAsync(context,ct);var canCloseSales=await salesFinalization.CanCloseAsync(context,ct);
            var cancelPrerequisite=await approvalPolicy.IsEligibleAsync(sql,context.Company,"SAL-14",ct);var closePrerequisite=await approvalPolicy.IsEligibleAsync(sql,context.Company,"SAL-15",ct);
            var canReadShipment=await shipmentAuthorization.CanReadAsync(context,ct);
            var shipmentRows=new System.Collections.Generic.Dictionary<string,FulfillmentShipmentRow?>();
            if(canReadShipment) foreach(var snapshot in snapshots) {
                var owner=InternalIdentityKeyV1.Encode(context.Company.Value); var fulfillment=InternalIdentityKeyV1.Encode(snapshot.Plan.Id.Value);
                shipmentRows[snapshot.Plan.Id.Value]=await db.Shipments.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.FulfillmentId==fulfillment,ct);
            }
            await using var inventory=new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(sql.Connection!).Options);
            await inventory.Database.UseTransactionAsync(sql,ct); var store=new SqlStockDepartureStore(inventory);
            var details=new System.Collections.Generic.List<(FulfillmentSourceSnapshot Source,System.Collections.Generic.IReadOnlyList<Hamgam.Inventory.Domain.StockDeparture> Departures,System.Collections.Generic.IReadOnlyList<InventoryReservationView> Reservations)>();
            var stockByLine=new System.Collections.Generic.Dictionary<(string Fulfillment,string Line),InventoryStockSituation?>();
            var destinations=new System.Collections.Generic.Dictionary<string,bool?>();
            foreach(var snapshot in snapshots) {
                if(!await inventoryCoverage.IsAuthoritativeAsync(sql,context.Company,snapshot.Plan.Id,ct)) return new("TechnicalFailure");
                var departures=await store.ReadFulfillmentHistoryAsync(sql,context.Company,snapshot.Plan.Id.Value,ct);
                var reservations=await store.ReadFulfillmentReservationsAsync(sql,context.Company,snapshot.Plan.Id.Value,ct);
                SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(snapshot.Plan,committed,departures);
                _=SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(context.Company,snapshot.Plan,departures);
                if(reservations.Any(x=>x.Remaining.Amount>0 && (x.Warehouse!=snapshot.Plan.WarehouseId || !snapshot.Plan.Lines.Any(l=>l.Id.Value==x.Line && l.Quantity.Uom==x.Original.Uom && committed.Any(c=>c.Id.Value==l.SalesOrderLineId && c.Product.Value==x.Good))))) return new("TechnicalFailure");
                if(snapshot.State is FulfillmentStoredState.Completed or FulfillmentStoredState.Cancelled && reservations.Any(x=>x.Remaining.Amount>0)) return new("TechnicalFailure");
                destinations[snapshot.Plan.Id.Value]=snapshot.Plan.Destination is null?false:await destinationCompleteness.IsCompleteAsync(snapshot.Plan.Destination,ct);
                foreach(var line in snapshot.Plan.Lines) {
                    var source=committed.Single(x=>x.Id.Value==line.SalesOrderLineId);
                    stockByLine[(snapshot.Plan.Id.Value,line.Id.Value)]=await store.ReadStockSituationAsync(sql,context.Company,snapshot.Plan.WarehouseId,source.Product.Value,ct);
                }
                details.Add((snapshot,departures,reservations));
            }
            string Amount(decimal n)=>n.ToString("G29",CultureInfo.InvariantCulture);
            var lineViews=committed.Select(line=> {
                var delivered=details.Where(x=>x.Source.Delivery is not null).SelectMany(x=>x.Source.Delivery!.Delivery.Lines).Where(x=>x.SalesOrderLineId==line.Id.Value).ToArray();
                var open=details.Where(x=>x.Source.State is FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress).SelectMany(x=>x.Source.Plan.Lines).Where(x=>x.SalesOrderLineId==line.Id.Value).ToArray();
                var term=terminated[line.Id.Value];
                if(term.Uom!=line.Quantity.Uom || term.Amount<0 || delivered.Any(x=>x.Quantity.Uom!=line.Quantity.Uom) || open.Any(x=>x.Quantity.Uom!=line.Quantity.Uom)) throw new InvalidOperationException("Inconsistent source quantity units.");
                var total=delivered.Sum(x=>x.Quantity.Amount); var allocated=open.Sum(x=>x.Quantity.Amount); var remaining=line.Quantity.Amount-total-term.Amount; var available=remaining-allocated;
                if(total<0 || remaining<0 || available<0) throw new InvalidOperationException("Inconsistent source quantities.");
                return new { lineId=line.Id.Value,productId=line.Product.Value,uom=line.Quantity.Uom.Value,committed=Amount(line.Quantity.Amount),delivered=Amount(total),terminated=Amount(term.Amount),remaining=Amount(remaining),openAllocated=Amount(allocated),unallocated=Amount(available),currentlyTerminable=Amount(available),status=total==0?"NotFulfilled":total==line.Quantity.Amount?"Fulfilled":"PartiallyFulfilled" };
            }).ToArray();
            var fulfillmentViews=details.Select(item=>new { id=item.Source.Plan.Id.Value,number=item.Source.Plan.BusinessNumber.Value,state=item.Source.State.ToString(),version=item.Source.Version,warehouseId=item.Source.Plan.WarehouseId,
                cancellation=item.Source.Plan.Cancellation is null?null:new { actorId=item.Source.Plan.Cancellation.Actor.Value,occurredAt=item.Source.Plan.Cancellation.At,reason=item.Source.Plan.Cancellation.Reason },
                destinationReady=destinations[item.Source.Plan.Id.Value],
                shipmentVisible=canReadShipment,shipment=canReadShipment && shipmentRows[item.Source.Plan.Id.Value] is { } sent ? new { id=InternalIdentityKeyV1.Decode(sent.Id),warehouseId=InternalIdentityKeyV1.Decode(sent.Warehouse),actorId=InternalIdentityKeyV1.Decode(sent.Actor),sent.OccurredAt,sent.Movement,sent.Carrier,sent.Tracking,sent.Route } : null,
                deliveryReadiness=new { authorized=canDeliver,blockers=new[] { !canDeliver?"Unauthorized":null,item.Source.State!=FulfillmentStoredState.InProgress?"NotInProgress":null,destinations[item.Source.Plan.Id.Value]!=true?"DestinationUnavailable":null,item.Source.Plan.Lines.Any(l=>item.Departures.Where(x=>x.LineId==l.Id.Value).Sum(x=>x.Quantity.Amount)!=l.Quantity.Amount)?"DepartureIncomplete":null,item.Source.Delivery is not null?"AlreadyDelivered":null }.Where(x=>x is not null).ToArray() },
                delivery=item.Source.Delivery is null?null:new { id=item.Source.Delivery.Delivery.Id.Value,documentId=item.Source.Delivery.Document.Id.Value,number=item.Source.Delivery.Document.Number.Value,occurredAt=item.Source.Delivery.Delivery.Occurrence },
                historicalReservations=item.Reservations.Where(x=>!item.Source.Plan.Lines.Any(l=>l.Id.Value==x.Line && l.Quantity.Uom==x.Original.Uom && committed.Any(c=>c.Id.Value==l.SalesOrderLineId && c.Product.Value==x.Good))).Select(SqlReservationCoordinator.Present).ToArray(),
                lines=item.Source.Plan.Lines.Select(line=> {
                    var departures=item.Departures.Where(x=>x.LineId==line.Id.Value).ToArray(); var reserved=item.Reservations.Where(x=>x.Line==line.Id.Value && x.Original.Uom==line.Quantity.Uom && committed.Any(c=>c.Id.Value==line.SalesOrderLineId && c.Product.Value==x.Good)).ToArray();
                    var departed=departures.Sum(x=>x.Quantity.Amount); var active=reserved.Sum(x=>x.Remaining.Amount);
                    if(departed>line.Quantity.Amount || active>line.Quantity.Amount-departed) throw new InvalidOperationException("Inconsistent Fulfillment progress.");
                    var stock=stockByLine[(item.Source.Plan.Id.Value,line.Id.Value)];
                    if(stock is not null && stock.OnHand.Uom!=line.Quantity.Uom) throw new InvalidOperationException("Stock unit mismatch.");
                    decimal? maximum=stock is null?null:Math.Min(line.Quantity.Amount-departed,Math.Min(stock.OnHand.Amount,stock.Reservable.Amount+active));
                    if(policy==ReservationPolicy.Required && maximum is not null) maximum=Math.Min(maximum.Value,active);
                    var blockers=new[] { !canDepart?"Unauthorized":null,item.Source.State is not (FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress)?"FinalFulfillment":null,destinations[item.Source.Plan.Id.Value]!=true?"DestinationUnavailable":null,departed==line.Quantity.Amount?"FullyDeparted":null,stock is null?"StockUnavailable":null,stock is not null && stock.OnHand.Amount==0?"NoOnHand":null,policy==ReservationPolicy.Required && active==0?"ReservationRequired":null,maximum is not null && maximum<=0 && stock is not null && stock.OnHand.Amount>0?"NoUnreservedCapacity":null }.Where(x=>x is not null).ToArray();
                    return new { lineId=line.Id.Value,salesOrderLineId=line.SalesOrderLineId,uom=line.Quantity.Uom.Value,allocated=Amount(line.Quantity.Amount),departed=Amount(departed),undeparted=Amount(line.Quantity.Amount-departed),physicalComplete=departed==line.Quantity.Amount,reserved=Amount(active),consumed=Amount(reserved.Sum(x=>x.Consumed.Amount)),released=Amount(reserved.Sum(x=>x.Released.Amount)),stock=stock is null?null:new { onHand=Amount(stock.OnHand.Amount),reservable=Amount(stock.Reservable.Amount),activeReserved=Amount(stock.ActiveReserved.Amount) },departureReadiness=new { authorized=canDepart,maximum=maximum is null?null:Amount(maximum.Value),blockers },departures=departures.Select(x=>new { id=x.Id.Value,amount=Amount(x.Quantity.Amount),x.OccurredAt }).ToArray(),reservations=reserved.Select(SqlReservationCoordinator.Present).ToArray() };
                }).ToArray() }).ToArray();
            if(details.SelectMany(x=>x.Source.Plan.Lines).Any(x=>!committed.Any(c=>c.Id.Value==x.SalesOrderLineId))) return new("TechnicalFailure");
            var overall=lineViews.All(x=>x.status=="Fulfilled")?"Fulfilled":lineViews.All(x=>x.status=="NotFulfilled")?"NotFulfilled":"PartiallyFulfilled";
            var finalization=order.Finalization is null?null:new { state=order.Finalization.State.ToString(),actorId=order.Finalization.Actor.Value,occurredAt=order.Finalization.At,reason=order.Finalization.Reason };
            var openExists=details.Any(x=>x.Source.State is FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress);var deliveredExists=details.Any(x=>x.Source.Delivery is not null);
            var cancelBlockers=new[] { !canCancelSales?"Unauthorized":null,!finalizationAvailable?"FinalizationStorageUnavailable":null,order.Finalization is not null?"AlreadyFinal":null,openExists?"OpenFulfillment":null,deliveredExists?"DeliveryExists":null,!cancelPrerequisite?"ApprovalContextRequired":null }.Where(x=>x is not null).ToArray();
            var closeBlockers=new[] { !canCloseSales?"Unauthorized":null,!finalizationAvailable?"FinalizationStorageUnavailable":null,order.Finalization is not null?"AlreadyFinal":null,openExists?"OpenFulfillment":null,lineViews.Any(x=>x.remaining!="0")?"RemainingCommitment":null,!closePrerequisite?"ApprovalContextRequired":null }.Where(x=>x is not null).ToArray();
            var view=new { salesOrderId,companyId=context.Company.Value,salesVersion=saved.Version,status=overall,finalization,finalizationReadiness=new { cancel=new { canProceed=cancelBlockers.Length==0,blockers=cancelBlockers },close=new { canProceed=closeBlockers.Length==0,blockers=closeBlockers } },reservationPolicy=policy.ToString(),advisory=true,lines=lineViews,terminationHistory,fulfillments=fulfillmentViews }; await tx.CommitAsync(ct); return new("Success",view);
        } catch(OperationCanceledException) { throw; } catch(ArgumentException) { return new("InvalidInput"); } catch(Exception) { return new("TechnicalFailure"); }
    }
}
