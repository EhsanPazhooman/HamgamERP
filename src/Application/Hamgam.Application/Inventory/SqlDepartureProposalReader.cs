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
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Inventory;

public sealed record DepartureProposal(string FulfillmentId,string LineId,string ExpectedVersion,string WarehouseId,Quantity Quantity,DateTimeOffset OccurredAt,IReadOnlyList<ReservationConsumption> Reservations);
public sealed record DepartureProposalResult(string Code,object? View=null);
// Advisory only: this transaction takes no business writes and does not replace INV-04 validation.
public sealed class SqlDepartureProposalReader(FulfillmentDbContext db,SqlFulfillmentPlanStore plans,SqlInventoryReservationCoverage coverage,SqlCheckpointReservationPolicy policies,ISalesTerminationCoverageReader terminations,ISalesDraftReferenceValidator references,IFulfillmentDestinationCompleteness destination,IEffectiveContextAccessor contexts,IStockDepartureHistoryAuthorizer readAuthorization,IReservationAuthorizer reservationAuthorization,ISalesDraftAuthorizer salesAuthorization,IDepartureAuthorizer departureAuthorization)
{
    public async Task<DepartureProposalResult> ReadAsync(DepartureProposal proposal,CancellationToken ct=default)
    {
        try {
            var context=await contexts.GetAsync(ct); if(context?.Actor is null || context.Company is null) return new("ContextUnavailable");
            if(!await readAuthorization.CanReadAsync(context,ct) || !await reservationAuthorization.CanReadAsync(context,ct) || !await salesAuthorization.CanReadAsync(context,ct)) return new("Unauthorized");
            if(proposal is null || proposal.Quantity is null || proposal.Reservations is null || proposal.OccurredAt==default || string.IsNullOrWhiteSpace(proposal.ExpectedVersion) || string.IsNullOrWhiteSpace(proposal.WarehouseId)) return new("InvalidInput");
            var owner=InternalIdentityKeyV1.Encode(context.Company.Value); var target=InternalIdentityKeyV1.Encode(proposal.FulfillmentId);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); var sql=tx.GetDbTransaction();
            var header=await db.Plans.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Id==target,ct); if(header is null) return new("NotFound");
            var source=InternalIdentityKeyV1.Decode(header.SalesOrderId);
            var snapshot=(await plans.ReadSourceSnapshotAsync(sql,context.Company,source,ct)).SingleOrDefault(x=>x.Plan.Id.Value==proposal.FulfillmentId); if(snapshot is null) return new("NotFound");
            var line=snapshot.Plan.Lines.SingleOrDefault(x=>x.Id.Value==proposal.LineId); if(line is null) return new("NotFound");
            if(!await coverage.IsAuthoritativeAsync(sql,context.Company,snapshot.Plan.Id,ct)) return new("TechnicalFailure");
            await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options); await sales.Database.UseTransactionAsync(sql,ct);
            var order=await new SqlSalesDraftStore(sales,references).ReadSavedAsync(context.Company,new SalesOrderId(source),ct);
            if(order.Order?.Commitment is null || await terminations.ReadAsync(sql,order.Order,ct) is null) return new("TechnicalFailure");
            var committed=order.Order.Commitment.Lines.SingleOrDefault(x=>x.Id.Value==line.SalesOrderLineId);
            SqlFulfillmentDepartureCoordinator.ValidateCommittedLine(line,committed,null);
            await using var products=new ProductDbContext(new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer(sql.Connection!).Options); await products.Database.UseTransactionAsync(sql,ct);
            var product=await new EfProductStore(products).FindAsync(context.Company,new ProductId(committed!.Product.Value),ct); if(product?.Kind!=ProductKind.Good) return new("TechnicalFailure");
            await using var inventory=new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(sql.Connection!).Options); await inventory.Database.UseTransactionAsync(sql,ct);
            var store=new SqlStockDepartureStore(inventory); var departures=await store.ReadFulfillmentHistoryAsync(sql,context.Company,proposal.FulfillmentId,ct);
            SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(snapshot.Plan,order.Order.Commitment.Lines,departures);
            var stocks=await store.ReadStockSituationAsync(sql,context.Company,snapshot.Plan.WarehouseId,committed.Product.Value,ct);
            var reservations=await store.ReadFulfillmentReservationsAsync(sql,context.Company,proposal.FulfillmentId,ct);
            var relevant=reservations.Where(x=>x.Line==line.Id.Value && x.Warehouse==snapshot.Plan.WarehouseId && x.Good==committed.Product.Value && x.Remaining.Amount>0).ToArray();
            var policy=await policies.ReadAsync(sql,context.Company,ct); if(policy is null) return new("TechnicalFailure");
            var blockers=new List<object>(); void Block(string code,string message)=>blockers.Add(new { code,message });
            if(order.Order.Finalization is not null) Block("FinalSalesOrder","سفارش فروش نهایی است.");
            if(!await departureAuthorization.CanDepartAsync(context,ct)) Block("Unauthorized","مجوز ثبت خروج وجود ندارد.");
            if(snapshot.Version!=proposal.ExpectedVersion) Block("StaleConflict","نسخه اجرا تغییر کرده است.");
            if(snapshot.State is not (FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress)) Block("FinalFulfillment","اجرا نهایی است.");
            if(snapshot.Plan.WarehouseId!=proposal.WarehouseId) Block("WarehouseMismatch","انبار با اجرای ثبت‌شده سازگار نیست.");
            if(snapshot.Plan.Destination is null || await destination.IsCompleteAsync(snapshot.Plan.Destination,ct)!=true) Block("DestinationUnavailable","مقصد معتبر و کامل نیست.");
            var departed=departures.Where(x=>x.LineId==line.Id.Value).Sum(x=>x.Quantity.Amount); var remaining=line.Quantity.Amount-departed;
            if(proposal.Quantity.Uom!=line.Quantity.Uom || proposal.Quantity.Amount<=0) Block("InvalidQuantity","مقدار یا واحد معتبر نیست.");
            else if(proposal.Quantity.Amount>remaining) Block("OverDeparture","مقدار از باقیمانده خروج بیشتر است.");
            if(stocks is null) Block("StockUnavailable","موجودی معتبر در دسترس نیست.");
            else if(stocks.OnHand.Uom!=line.Quantity.Uom) Block("StockUnitMismatch","واحد موجودی ناسازگار است.");
            else if(proposal.Quantity.Amount>stocks.OnHand.Amount) Block("InsufficientStock","موجودی فیزیکی کافی نیست.");
            var mapping=proposal.Reservations; var invalid=mapping.Any(x=>x is null || x.Quantity is null || x.Quantity.Amount<=0 || x.Quantity.Uom!=line.Quantity.Uom || !relevant.Any(r=>r.Id==x.ReservationId && r.Remaining.Amount>=x.Quantity.Amount)) || mapping.Select(x=>x.ReservationId).Distinct(StringComparer.Ordinal).Count()!=mapping.Count;
            var consumed=invalid?0:mapping.Sum(x=>x.Quantity.Amount);
            if(invalid || consumed>proposal.Quantity.Amount) Block("InvalidReservationMapping","نگاشت رزرو یا مقدار مصرف معتبر نیست.");
            if(policy==ReservationPolicy.Required && (invalid || consumed!=proposal.Quantity.Amount)) Block("ReservationRequired","پوشش کامل رزرو برای خروج لازم است.");
            if(!invalid && relevant.Sum(x=>x.Remaining.Amount)-consumed>remaining-proposal.Quantity.Amount) Block("LineReservationConflict","رزرو فعال با باقیمانده خط ناسازگار می‌شود.");
            if(!invalid && stocks is not null && stocks.ActiveReserved.Amount-consumed>stocks.OnHand.Amount-proposal.Quantity.Amount) Block("StockReservationConflict","خروج موجودی رزروشده دیگر را نقض می‌کند.");
            string Amount(decimal x)=>x.ToString("G29",CultureInfo.InvariantCulture);
            var view=new { advisory=true,canProceed=blockers.Count==0,versionMismatch=snapshot.Version!=proposal.ExpectedVersion,currentVersion=snapshot.Version,fulfillmentId=proposal.FulfillmentId,lineId=proposal.LineId,salesOrderId=source,salesOrderLineId=line.SalesOrderLineId,goodId=committed.Product.Value,warehouseId=snapshot.Plan.WarehouseId,uom=line.Quantity.Uom.Value,allocated=Amount(line.Quantity.Amount),departed=Amount(departed),undeparted=Amount(remaining),onHand=stocks is null?null:Amount(stocks.OnHand.Amount),activeReserved=Amount(relevant.Sum(x=>x.Remaining.Amount)),policy=policy.ToString(),blockers };
            await tx.CommitAsync(ct); return new("Success",view);
        } catch(OperationCanceledException) { throw; } catch(ArgumentException) { return new("InvalidInput"); } catch(Exception) { return new("TechnicalFailure"); }
    }
}
