using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Visibility;

// Operations-specific projection of owner facts. Prices and commercial snapshots are never returned.
public sealed class SqlOperationsAttentionReader(FulfillmentDbContext db,SqlFulfillmentPlanStore plans,ISalesDraftReferenceValidator references,ISalesTerminationCoverageReader terminations,SqlInventoryReservationCoverage inventoryCoverage,SqlCheckpointReservationPolicy policyReader,IFulfillmentDestinationCompleteness destination,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,IReservationAuthorizer? reservations,IStockDepartureHistoryAuthorizer? departures,IDeliveryHistoryAuthorizer? deliveries,IShipmentAuthorizer? shipments,IDepartureAuthorizer? departureAction,IDeliveryAuthorizer? deliveryAction,TimeProvider clock,ICancelFulfillmentAuthorizer? cancellationAction=null,IDestinationChangeAuthorizer? destinationAction=null,IMaintainFulfillmentAuthorizer? maintenanceAction=null,IPlanFulfillmentAuthorizer? planningAction=null)
{
    public async Task<VisibilityResult> ReadAsync(string filter,int limit,string? after,CancellationToken ct=default)
    {
        if(contexts is null || visibility is null || reservations is null || departures is null || deliveries is null || departureAction is null || deliveryAction is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(!await visibility.CanReadOperationsAttentionAsync(context,ct) || !await reservations.CanReadAsync(context,ct) || !await departures.CanReadAsync(context,ct) || !await deliveries.CanReadAsync(context,ct))return new("Unauthorized");
        if(filter is not ("all" or "unallocated" or "open") || limit is <1 or >50)return new("InvalidInput");
        try {
            var owner=InternalIdentityKeyV1.Encode(context.Company.Value);var cursor=after is null?null:InternalIdentityKeyV1.Encode(after);var start=clock.GetUtcNow();
            var canDepart=await departureAction.CanDepartAsync(context,ct);var canDeliver=await deliveryAction.CanDeliverAsync(context,ct);var canReserve=await reservations.CanCreateAsync(context,ct);var canRelease=await reservations.CanReleaseAsync(context,ct);var canCancel=cancellationAction is not null && await cancellationAction.CanCancelAsync(context,ct);var canChangeDestination=destinationAction is not null && await destinationAction.CanChangeDestinationAsync(context,ct);var canMaintain=maintenanceAction is not null && await maintenanceAction.CanMaintainAsync(context,ct);var canPlan=planningAction is not null && await planningAction.CanPlanAsync(context,ct);var canReadShipment=shipments is not null && await shipments.CanReadAsync(context,ct);
            // Enumerate candidate IDs without holding Sales locks while acquiring
            // Fulfillment source locks. Each projection below rechecks the owner facts.
            var connectionString=db.Database.GetConnectionString();if(string.IsNullOrWhiteSpace(connectionString))throw new InvalidOperationException("Database connection unavailable.");
            SalesDraftHeader[] headers;
            await using(var enumeration=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connectionString).Options)) {
                var size=limit+1;var query=cursor is null?enumeration.DraftHeaders.FromSqlInterpolated($"SELECT TOP ({size}) * FROM [sales].[SalesOrders] WHERE [Company]={owner} AND [State]=1 ORDER BY SUBSTRING([Id],3,256),DATALENGTH([Id]),[Id]"):PageAfter(enumeration,owner,cursor,size);
                headers=await query.AsNoTracking().ToArrayAsync(ct);
            }
            var scanned=headers.Take(limit).ToArray();var items=new System.Collections.Generic.List<object>();
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var sql=tx.GetDbTransaction();
            await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options);await sales.Database.UseTransactionAsync(sql,ct);
            await using var inventory=new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(sql.Connection!).Options);await inventory.Database.UseTransactionAsync(sql,ct);var stock=new SqlStockDepartureStore(inventory);
            var policy=await policyReader.ReadAsync(sql,context.Company,ct);
            string Amount(decimal n)=>n.ToString("G29",CultureInfo.InvariantCulture);
            foreach(var header in scanned) {
                var id=InternalIdentityKeyV1.Decode(header.Id);var snapshots=await plans.ReadSourceSnapshotAsync(sql,context.Company,id,ct);
                var saved=await new SqlSalesDraftStore(sales,references).ReadSavedAsync(context.Company,new SalesOrderId(id),ct);var order=saved.Order;
                if(order?.Commitment is null || order.Finalization is not null || string.IsNullOrWhiteSpace(saved.Version)){items.Add(new {salesOrderId=id,availability="SourceChanged",lines=(object?)null,fulfillments=(object?)null});continue;}
                var terminated=await terminations.ReadAsync(sql,order,ct);
                if(terminated is null){items.Add(new {salesOrderId=id,version=saved.Version,availability="TerminationCoverageUnavailable",lines=(object?)null,fulfillments=(object?)null});continue;}
                var committed=order.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good).ToArray();if(committed.Length!=terminated.Count || committed.Any(x=>!terminated.ContainsKey(x.Id.Value)))throw new InvalidOperationException("Inconsistent termination source.");
                var lines=committed.Select(line=>{
                    var delivered=snapshots.Where(x=>x.Delivery is not null).SelectMany(x=>x.Delivery!.Delivery.Lines).Where(x=>x.SalesOrderLineId==line.Id.Value).Select(x=>x.Quantity).ToArray();
                    var open=snapshots.Where(x=>x.State is FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress).SelectMany(x=>x.Plan.Lines).Where(x=>x.SalesOrderLineId==line.Id.Value).Select(x=>x.Quantity).ToArray();
                    var term=terminated[line.Id.Value];if(term.Uom!=line.Quantity.Uom || delivered.Concat(open).Any(x=>x.Uom!=line.Quantity.Uom))throw new InvalidOperationException("Inconsistent units.");
                    var remaining=line.Quantity.Amount-delivered.Sum(x=>x.Amount)-term.Amount;var allocated=open.Sum(x=>x.Amount);if(remaining<0 || allocated>remaining)throw new InvalidOperationException("Inconsistent capacity.");
                    return new {lineId=line.Id.Value,productId=line.Product.Value,uom=line.Quantity.Uom.Value,committed=Amount(line.Quantity.Amount),delivered=Amount(delivered.Sum(x=>x.Amount)),terminated=Amount(term.Amount),remaining=Amount(remaining),openAllocated=Amount(allocated),unallocated=Amount(remaining-allocated),unallocatedValue=remaining-allocated};
                }).ToArray();
                if(snapshots.SelectMany(x=>x.Plan.Lines).Any(x=>!committed.Any(c=>c.Id.Value==x.SalesOrderLineId)))throw new InvalidOperationException("Invalid Fulfillment source line.");
                var fulfillmentItems=new System.Collections.Generic.List<object>();
                foreach(var snapshot in snapshots) {
                    var known=await inventoryCoverage.IsAuthoritativeAsync(sql,context.Company,snapshot.Plan.Id,ct);var facts=known?await stock.ReadFulfillmentHistoryAsync(sql,context.Company,snapshot.Plan.Id.Value,ct):null;var held=known?await stock.ReadFulfillmentReservationsAsync(sql,context.Company,snapshot.Plan.Id.Value,ct):null;
                    if(facts is not null)SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(snapshot.Plan,committed,facts);
                    if(held is not null && held.Any(x=>x.Remaining.Amount>0 && !snapshot.Plan.Lines.Any(l=>l.Id.Value==x.Line && l.Quantity.Uom==x.Remaining.Uom && x.Warehouse==snapshot.Plan.WarehouseId && committed.Any(c=>c.Id.Value==l.SalesOrderLineId && c.Product.Value==x.Good))))throw new InvalidOperationException("Invalid active reservation source.");
                    var destinationReady=snapshot.Plan.Destination is null?false:await destination.IsCompleteAsync(snapshot.Plan.Destination,ct);
                    var physical=facts is null?null:SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(context.Company,snapshot.Plan,facts);
                    if(physical is not null && physical.Any(x=>x.Departed.Amount>x.Allocated.Amount))throw new InvalidOperationException("Invalid departure totals.");
                    var shipment=canReadShipment?await db.Shipments.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.FulfillmentId==InternalIdentityKeyV1.Encode(snapshot.Plan.Id.Value),ct):null;
                    var executionLines=new System.Collections.Generic.List<object>();
                    foreach(var line in snapshot.Plan.Lines) {
                        var source=committed.Single(x=>x.Id.Value==line.SalesOrderLineId);var fact=physical?.Single(x=>x.Id==line.Id);var relevant=held?.Where(x=>x.Line==line.Id.Value && x.Warehouse==snapshot.Plan.WarehouseId && x.Good==source.Product.Value && x.Remaining.Uom==line.Quantity.Uom).ToArray();
                        if(held is not null && held.Any(x=>x.Line==line.Id.Value && x.Remaining.Amount>0 && (x.Warehouse!=snapshot.Plan.WarehouseId || x.Good!=source.Product.Value || x.Remaining.Uom!=line.Quantity.Uom)))throw new InvalidOperationException("Invalid reservation provenance.");
                        var active=relevant?.Sum(x=>x.Remaining.Amount);var undeparted=fact is null?(decimal?)null:line.Quantity.Amount-fact.Departed.Amount;if(active is not null && undeparted is not null && active>undeparted)throw new InvalidOperationException("Reservations exceed allocation.");
                        var situation=known?await stock.ReadStockSituationAsync(sql,context.Company,snapshot.Plan.WarehouseId,source.Product.Value,ct):null;
                        if(situation is not null && situation.OnHand.Uom!=line.Quantity.Uom)throw new InvalidOperationException("Stock unit mismatch.");
                        var blockers=new[] {!canDepart?"Unauthorized":null,snapshot.State is not (FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress)?"FinalFulfillment":null,destinationReady!=true?"DestinationUnavailable":null,!known?"InventoryHistoryUnavailable":null,policy is null?"PolicyUnavailable":null,situation is null?"StockUnavailable":null,undeparted==0?"NothingRemaining":null,situation is not null && undeparted is not null && situation.OnHand.Amount<undeparted?"InsufficientStockForRemaining":null,situation is not null && active is not null && undeparted is not null && situation.Reservable.Amount+active<undeparted?"InsufficientReservableForRemaining":null,policy==ReservationPolicy.Required && active is not null && undeparted is not null && active<undeparted?"ReservationShortfallForRemaining":null}.OfType<string>().ToArray();
                        var departureReadiness=Readiness("StockDeparture","FulfillmentLine",line.Id.Value,canDepart,blockers,destinationReady is null || !known || policy is null || situation is null,clock.GetUtcNow(),new {fulfillmentId=snapshot.Plan.Id.Value,warehouseId=snapshot.Plan.WarehouseId,uom=line.Quantity.Uom.Value,undeparted=undeparted is null?null:Amount(undeparted.Value),reserved=active is null?null:Amount(active.Value),onHand=situation is null?null:Amount(situation.OnHand.Amount),reservationPolicy=policy?.ToString()});
                        // Reservation requires an explicit positive proposal and is never
                        // inferred Ready from remaining capacity alone. CP-01 applies to
                        // departure, not to whether a reservation may be created.
                        var reserveBlockers=new[] {snapshot.State is not (FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress)?"FinalFulfillment":null,!known?"InventoryHistoryUnavailable":null,policy is null?"PolicyUnavailable":null,situation is null?"StockUnavailable":null,undeparted is not null && active is not null && undeparted<=active?"NoReservationCapacity":null,situation is not null && situation.Reservable.Amount<=0?"NoReservableStock":null}.OfType<string>().ToArray();
                        var reservationReadiness=ProposalReadiness("ReservationCreate","FulfillmentLine",line.Id.Value,canReserve,reserveBlockers,!known || policy is null || situation is null || undeparted is null || active is null,clock.GetUtcNow(),new {fulfillmentId=snapshot.Plan.Id.Value,warehouseId=snapshot.Plan.WarehouseId,uom=line.Quantity.Uom.Value,undeparted=undeparted is null?null:Amount(undeparted.Value),reserved=active is null?null:Amount(active.Value),reservable=situation is null?null:Amount(situation.Reservable.Amount)});
                        executionLines.Add(new {lineId=line.Id.Value,salesLineId=line.SalesOrderLineId,productId=source.Product.Value,uom=line.Quantity.Uom.Value,allocated=Amount(line.Quantity.Amount),departed=fact is null?null:Amount(fact.Departed.Amount),undeparted=undeparted is null?null:Amount(undeparted.Value),reserved=active is null?null:Amount(active.Value),stock=situation is null?null:new {onHand=Amount(situation.OnHand.Amount),reservable=Amount(situation.Reservable.Amount)},reservationReadiness,reservations=relevant?.Select(x=>new {x.Id,x.Version,original=Amount(x.Original.Amount),remaining=Amount(x.Remaining.Amount),createdAt=x.CreatedAt,releaseReadiness=ProposalReadiness("ReservationRelease","Reservation",x.Id,canRelease,x.Remaining.Amount<=0?["NothingReserved"]:[],false,clock.GetUtcNow(),new {remaining=Amount(x.Remaining.Amount),uom=x.Remaining.Uom.Value})}).ToArray(),departures=facts?.Where(x=>x.LineId==line.Id.Value).Select(x=>new {id=x.Id.Value,quantity=Amount(x.Quantity.Amount),occurredAt=x.OccurredAt}).ToArray(),blockers,departureReadiness});
                    }
                    var delivery=snapshot.Delivery;var complete=physical is null?(bool?)null:physical.All(x=>x.Allocated==x.Departed);
                    var deliveryBlockers=new[] {!canDeliver?"Unauthorized":null,snapshot.State!=FulfillmentStoredState.InProgress?"NotInProgress":null,destinationReady!=true?"DestinationUnavailable":null,complete is null?"InventoryHistoryUnavailable":complete==false?"DepartureIncomplete":null,delivery is not null?"AlreadyDelivered":null}.OfType<string>().ToArray();
                    var deliveryReadiness=Readiness("SuccessfulDelivery","Fulfillment",snapshot.Plan.Id.Value,canDeliver,deliveryBlockers,destinationReady is null || complete is null,clock.GetUtcNow(),new {state=snapshot.State.ToString(),destinationReady,physicalComplete=complete,deliveryId=delivery?.Delivery.Id.Value});
                    // State is a stored owner fact; departure and reservation
                    // history can be unknown for legacy Fulfillments.
                    var noDeparture=physical is not null && physical.All(x=>x.Departed.Amount==0);
                    var maintenanceBlockers=new[] {snapshot.State!=FulfillmentStoredState.Planned?"NotPlanned":null,!known?"InventoryHistoryUnavailable":null,physical is not null && !noDeparture?"DepartureExists":null}.OfType<string>().ToArray();
                    var destinationReadiness=ProposalReadiness("FulfillmentDestinationMaintenance","Fulfillment",snapshot.Plan.Id.Value,canChangeDestination,maintenanceBlockers,!known || physical is null,clock.GetUtcNow(),new {state=snapshot.State.ToString(),departureRecorded=physical is null?(bool?)null:!noDeparture});
                    var cancellationReadiness=ProposalReadiness("FulfillmentCancellation","Fulfillment",snapshot.Plan.Id.Value,canCancel,maintenanceBlockers,!known || physical is null || held is null,clock.GetUtcNow(),new {state=snapshot.State.ToString(),departureRecorded=physical is null?(bool?)null:!noDeparture,activeReservations=held?.Count(x=>x.Remaining.Amount>0)});
                    var plannedScopeReadiness=ProposalReadiness("FulfillmentPlannedScopeMaintenance","Fulfillment",snapshot.Plan.Id.Value,canMaintain,maintenanceBlockers,!known || physical is null || held is null,clock.GetUtcNow(),new {state=snapshot.State.ToString(),departureRecorded=physical is null?(bool?)null:!noDeparture,activeReservations=held?.Count(x=>x.Remaining.Amount>0)});
                    var destinationValue=snapshot.Plan.Destination is null?null:CheckpointDestinationSnapshot.ReadDisplayValue(snapshot.Plan.Destination);
                    fulfillmentItems.Add(new {id=snapshot.Plan.Id.Value,number=snapshot.Plan.BusinessNumber.Value,version=snapshot.Version,state=snapshot.State.ToString(),warehouseId=snapshot.Plan.WarehouseId,destinationReady,destination=destinationValue,destinationFormat=destinationValue is null?"Unavailable":"CheckpointV1",inventoryHistoryKnown=known,shipmentVisibility=canReadShipment?"Available":"Unavailable",shipmentId=shipment is null?null:InternalIdentityKeyV1.Decode(shipment.Id),shipment=shipment is null?null:new {movement=shipment.Movement,shipment.Carrier,shipment.Tracking,shipment.Route,shipment.OccurredAt},delivery=delivery is null?null:new {id=delivery.Delivery.Id.Value,documentId=delivery.Document.Id.Value,documentNumber=delivery.Document.Number.Value,receiver=delivery.Delivery.Receiver,occurredAt=delivery.Delivery.Occurrence},lines=executionLines.ToArray(),deliveryBlockers,deliveryReadiness,destinationReadiness,cancellationReadiness,plannedScopeReadiness});
                }
                var hasOpen=snapshots.Any(x=>x.State is FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress);
                if(filter=="open" && !hasOpen || filter=="unallocated" && !lines.Any(x=>x.unallocatedValue>0))continue;
                var planningBlockers=lines.Any(x=>x.unallocatedValue>0)?Array.Empty<string>():["NoPlanningCapacity"];
                var planningReadiness=ProposalReadiness("FulfillmentPlanning","SalesOrder",id,canPlan,planningBlockers,false,clock.GetUtcNow(),new {sourceVersion=saved.Version});
                items.Add(new {planningReadiness,salesOrderId=id,sourceCustomerOrderId=order.Source?.Value,version=saved.Version,availability="Available",reservationPolicy=policy?.ToString(),lines=lines.Select(x=>new {x.lineId,x.productId,x.uom,x.committed,x.delivered,x.terminated,x.remaining,x.openAllocated,x.unallocated}).ToArray(),fulfillments=fulfillmentItems.ToArray()});
            }
            var next=headers.Length>limit && scanned.Length>0?InternalIdentityKeyV1.Decode(scanned[^1].Id):null;
            await tx.CommitAsync(ct);return new("Success",new {items=items.ToArray(),nextCursor=next,hasMore=next is not null,scanned=scanned.Length,coverage="OperationsPage",partialVisibility=true,sourceReadsAtomic=false,asOf=clock.GetUtcNow(),readStartedAt=start,freshness="LiveSourceReads",advisory=true});
        } catch(OperationCanceledException){throw;} catch(ArgumentException){return new("InvalidInput");} catch(Exception){return new("TechnicalFailure");}
    }
    internal static object Readiness(string action,string objectType,string objectId,bool authorized,string[] codes,bool incomplete,DateTimeOffset asOf,object evidence)
    {
        var visible=authorized?codes:["Unauthorized"];
        var state=!authorized?"Unauthorized":incomplete?"Unavailable":visible.Length>0?"Blocked":"Ready";
        return new {action,state,objectType,objectId,asOf,advisory=true,evidence=authorized?evidence:null,blockers=visible.Select(code=>new {code,action,objectType,objectId,asOf,correction=code switch {"DestinationUnavailable"=>"ProvideValidDestination","InventoryHistoryUnavailable"=>"RestoreInventoryEvidence","DepartureHistoryUnavailable"=>"RestoreInventoryEvidence","PolicyUnavailable"=>"RestoreReservationPolicy","StockUnavailable"=>"RestoreStockEvidence","InsufficientStockForRemaining"=>"IncreasePhysicalStockOrReduceProposal","InsufficientReservableForRemaining"=>"FreeReservableStockOrReduceProposal","ReservationShortfallForRemaining"=>"ReserveRequiredQuantity","DepartureIncomplete"=>"CompletePhysicalDeparture","NothingRemaining"=>"NoDepartureRemaining","NotInProgress"=>"UseEligibleFulfillment","FinalFulfillment"=>"UseOpenFulfillment","AlreadyDelivered"=>"ReviewExistingDelivery",_=>"ObtainAuthorization"}}).ToArray()};
    }
    // The read has no action proposal, so it can expose certain independent
    // blockers but must not promise the proposed command will be accepted.
    private static object ProposalReadiness(string action,string objectType,string objectId,bool authorized,string[] codes,bool incomplete,DateTimeOffset asOf,object evidence)
    {
        var visible=authorized?codes:["Unauthorized"];
        var state=!authorized?"Unauthorized":incomplete?"Unavailable":visible.Length>0?"Blocked":"Unknown";
        return new {action,state,objectType,objectId,asOf,advisory=true,evidence=authorized?evidence:null,blockers=visible.Select(code=>new {code,action,objectType,objectId,asOf,correction=code switch {"NotPlanned"=>"UsePlannedFulfillment","DepartureExists"=>"ReviewDepartureHistory","FinalFulfillment"=>"UseOpenFulfillment","InventoryHistoryUnavailable"=>"RestoreInventoryEvidence","PolicyUnavailable"=>"RestoreReservationPolicy","StockUnavailable"=>"RestoreStockEvidence","NoReservationCapacity"=>"ReviewReservationCapacity","NoReservableStock"=>"FreeReservableStock","NothingReserved"=>"ReviewReservationHistory","NoPlanningCapacity"=>"ReviewPlanningCapacity",_=>"ObtainAuthorization"}}).ToArray()};
    }
    private static IQueryable<SalesDraftHeader> PageAfter(SalesOrderPersistenceContext sales,byte[] company,byte[] encoded,int limit)
    {
        var key=encoded.AsSpan(2).ToArray();var length=encoded.Length;
        return sales.DraftHeaders.FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [sales].[SalesOrders] WHERE [Company]={company} AND [State]=1 AND (SUBSTRING([Id],3,256)>{key} OR (SUBSTRING([Id],3,256)={key} AND DATALENGTH([Id])>{length})) ORDER BY SUBSTRING([Id],3,256),DATALENGTH([Id]),[Id]");
    }
}
