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
public sealed class SqlFulfillmentProgressReader(FulfillmentDbContext db,SqlFulfillmentPlanStore plans,ISalesDraftReferenceValidator references,ISalesTerminationCoverageReader terminations,SqlInventoryReservationCoverage inventoryCoverage,IEffectiveContextAccessor? contexts,ISalesDraftAuthorizer? salesAuthorization,IStockDepartureHistoryAuthorizer? departuresAuthorization,IReservationAuthorizer? reservationAuthorization,IDeliveryHistoryAuthorizer? deliveryAuthorization)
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
            var terminated=await terminations.ReadAsync(sql,order,ct); if(terminated is null) return new("TechnicalFailure");
            var committed=order.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good).ToArray();
            if(terminated.Count!=committed.Length || committed.Any(x=>!terminated.ContainsKey(x.Id.Value))) return new("TechnicalFailure");
            await using var inventory=new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(sql.Connection!).Options);
            await inventory.Database.UseTransactionAsync(sql,ct); var store=new SqlStockDepartureStore(inventory);
            var details=new System.Collections.Generic.List<(FulfillmentSourceSnapshot Source,System.Collections.Generic.IReadOnlyList<Hamgam.Inventory.Domain.StockDeparture> Departures,System.Collections.Generic.IReadOnlyList<InventoryReservationView> Reservations)>();
            foreach(var snapshot in snapshots) {
                if(!await inventoryCoverage.IsAuthoritativeAsync(sql,context.Company,snapshot.Plan.Id,ct)) return new("TechnicalFailure");
                var departures=await store.ReadFulfillmentHistoryAsync(sql,context.Company,snapshot.Plan.Id.Value,ct);
                var reservations=await store.ReadFulfillmentReservationsAsync(sql,context.Company,snapshot.Plan.Id.Value,ct);
                SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(snapshot.Plan,committed,departures);
                _=SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(context.Company,snapshot.Plan,departures);
                if(reservations.Any(x=>x.Remaining.Amount>0 && (x.Warehouse!=snapshot.Plan.WarehouseId || !snapshot.Plan.Lines.Any(l=>l.Id.Value==x.Line && l.Quantity.Uom==x.Original.Uom && committed.Any(c=>c.Id.Value==l.SalesOrderLineId && c.Product.Value==x.Good))))) return new("TechnicalFailure");
                if(snapshot.State is FulfillmentStoredState.Completed or FulfillmentStoredState.Cancelled && reservations.Any(x=>x.Remaining.Amount>0)) return new("TechnicalFailure");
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
                return new { lineId=line.Id.Value,productId=line.Product.Value,uom=line.Quantity.Uom.Value,committed=Amount(line.Quantity.Amount),delivered=Amount(total),terminated=Amount(term.Amount),remaining=Amount(remaining),openAllocated=Amount(allocated),unallocated=Amount(available),status=total==0?"NotFulfilled":total==line.Quantity.Amount?"Fulfilled":"PartiallyFulfilled" };
            }).ToArray();
            var fulfillmentViews=details.Select(item=>new { id=item.Source.Plan.Id.Value,number=item.Source.Plan.BusinessNumber.Value,state=item.Source.State.ToString(),version=item.Source.Version,warehouseId=item.Source.Plan.WarehouseId,
                delivery=item.Source.Delivery is null?null:new { id=item.Source.Delivery.Delivery.Id.Value,documentId=item.Source.Delivery.Document.Id.Value,number=item.Source.Delivery.Document.Number.Value,occurredAt=item.Source.Delivery.Delivery.Occurrence },
                historicalReservations=item.Reservations.Where(x=>!item.Source.Plan.Lines.Any(l=>l.Id.Value==x.Line && l.Quantity.Uom==x.Original.Uom && committed.Any(c=>c.Id.Value==l.SalesOrderLineId && c.Product.Value==x.Good))).Select(SqlReservationCoordinator.Present).ToArray(),
                lines=item.Source.Plan.Lines.Select(line=> {
                    var departures=item.Departures.Where(x=>x.LineId==line.Id.Value).ToArray(); var reserved=item.Reservations.Where(x=>x.Line==line.Id.Value && x.Original.Uom==line.Quantity.Uom && committed.Any(c=>c.Id.Value==line.SalesOrderLineId && c.Product.Value==x.Good)).ToArray();
                    var departed=departures.Sum(x=>x.Quantity.Amount); var active=reserved.Sum(x=>x.Remaining.Amount);
                    if(departed>line.Quantity.Amount || active>line.Quantity.Amount-departed) throw new InvalidOperationException("Inconsistent Fulfillment progress.");
                    return new { lineId=line.Id.Value,salesOrderLineId=line.SalesOrderLineId,uom=line.Quantity.Uom.Value,allocated=Amount(line.Quantity.Amount),departed=Amount(departed),undeparted=Amount(line.Quantity.Amount-departed),physicalComplete=departed==line.Quantity.Amount,reserved=Amount(active),consumed=Amount(reserved.Sum(x=>x.Consumed.Amount)),released=Amount(reserved.Sum(x=>x.Released.Amount)),departures=departures.Select(x=>new { id=x.Id.Value,amount=Amount(x.Quantity.Amount),x.OccurredAt }).ToArray(),reservations=reserved.Select(SqlReservationCoordinator.Present).ToArray() };
                }).ToArray() }).ToArray();
            if(details.SelectMany(x=>x.Source.Plan.Lines).Any(x=>!committed.Any(c=>c.Id.Value==x.SalesOrderLineId))) return new("TechnicalFailure");
            var overall=lineViews.All(x=>x.status=="Fulfilled")?"Fulfilled":lineViews.All(x=>x.status=="NotFulfilled")?"NotFulfilled":"PartiallyFulfilled";
            var view=new { salesOrderId,status=overall,lines=lineViews,fulfillments=fulfillmentViews }; await tx.CommitAsync(ct); return new("Success",view);
        } catch(OperationCanceledException) { throw; } catch(ArgumentException) { return new("InvalidInput"); } catch(Exception) { return new("TechnicalFailure"); }
    }
}
