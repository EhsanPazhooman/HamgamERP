using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Sales;

public sealed record SalesFinalizationReadResult(string Code,object? View=null);
public sealed class SqlSalesFinalizationRead(FulfillmentDbContext db,SqlFulfillmentPlanStore plans,ISalesDraftReferenceValidator references,ISalesTerminationCoverageReader coverage,SqlCheckpointApprovalPolicy policy,IEffectiveContextAccessor? contexts,ISalesDraftAuthorizer? readAuthorization,ISalesFinalizationAuthorizer? actionAuthorization)
{
    public async Task<SalesFinalizationReadResult> ReadAsync(string id,CancellationToken ct=default)
    {
        if(contexts is null || readAuthorization is null || actionAuthorization is null)return new("ContextUnavailable");
        try {
            var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
            if(!await readAuthorization.CanReadAsync(context,ct))return new("Unauthorized");
            var orderId=new SalesOrderId(id);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var sql=tx.GetDbTransaction();
            var snapshots=await plans.ReadSourceSnapshotAsync(sql,context.Company,id,ct);
            await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options);await sales.Database.UseTransactionAsync(sql,ct);
            var companyKey=InternalIdentityKeyV1.Encode(context.Company.Value);var orderKey=InternalIdentityKeyV1.Encode(id);
            if(!await sales.DraftHeaders.AsNoTracking().AnyAsync(x=>x.Company==companyKey && x.Id==orderKey,ct))return new("NotFound");
            var material=await new SqlSalesDraftStore(sales,references).ReadSavedAsync(context.Company,orderId,ct);var order=material.Order;if(order?.Commitment is null)return new("NotFound");
            var terminated=await coverage.ReadAsync(sql,order,ct);if(terminated is null || coverage is not SqlCheckpointTerminationCoverageReader reader)return new("TechnicalFailure");
            var events=await reader.ReadHistoryAsync(sql,order,ct);if(events is null)return new("TechnicalFailure");var schemaReady=await reader.IsFinalizationAvailableAsync(sql,ct);
            var goods=order.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good).ToArray();if(goods.Length!=order.Commitment.Lines.Count || terminated.Count!=goods.Length)return new("TechnicalFailure");
            string Amount(decimal x)=>x.ToString("G29",CultureInfo.InvariantCulture);
            var lines=goods.Select(line=> {var delivered=snapshots.Where(x=>x.Delivery is not null).SelectMany(x=>x.Delivery!.Delivery.Lines).Where(x=>x.SalesOrderLineId==line.Id.Value).Select(x=>x.Quantity).ToArray();var open=snapshots.Where(x=>x.State is FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress).SelectMany(x=>x.Plan.Lines).Where(x=>x.SalesOrderLineId==line.Id.Value).Select(x=>x.Quantity).ToArray();
                if(!terminated.TryGetValue(line.Id.Value,out var term) || term.Uom!=line.Quantity.Uom || delivered.Concat(open).Any(x=>x.Uom!=line.Quantity.Uom || x.Amount<=0))throw new InvalidOperationException("Invalid source quantities.");
                var deliveredAmount=delivered.Sum(x=>x.Amount);var allocated=open.Sum(x=>x.Amount);var remaining=checked(line.Quantity.Amount-deliveredAmount-term.Amount);var terminable=checked(remaining-allocated);if(remaining<0 || terminable<0)throw new InvalidOperationException("Contradictory source quantities.");
                return new { lineId=line.Id.Value,productId=line.Product.Value,uom=line.Quantity.Uom.Value,committed=Amount(line.Quantity.Amount),delivered=Amount(deliveredAmount),terminated=Amount(term.Amount),remaining=Amount(remaining),openAllocated=Amount(allocated),currentlyTerminable=Amount(terminable),status=deliveredAmount==0?"NotFulfilled":deliveredAmount==line.Quantity.Amount?"Fulfilled":"PartiallyFulfilled" };}).ToArray();
            if(snapshots.SelectMany(x=>x.Plan.Lines).Any(x=>!goods.Any(g=>g.Id.Value==x.SalesOrderLineId)))return new("TechnicalFailure");
            var hasOpen=snapshots.Any(x=>x.State is FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress);var hasDelivery=snapshots.Any(x=>x.Delivery is not null);
            var canCancel=await actionAuthorization.CanCancelAsync(context,ct);var canClose=await actionAuthorization.CanCloseAsync(context,ct);var cancelPolicy=await policy.IsEligibleAsync(sql,context.Company,"SAL-14",ct);var closePolicy=await policy.IsEligibleAsync(sql,context.Company,"SAL-15",ct);
            var cancel=new[] { !canCancel?"Unauthorized":null,!schemaReady?"FinalizationStorageUnavailable":null,order.Finalization is not null?"AlreadyFinal":null,hasOpen?"OpenFulfillment":null,hasDelivery?"DeliveryExists":null,!cancelPolicy?"ApprovalContextRequired":null }.Where(x=>x is not null).ToArray();
            var close=new[] { !canClose?"Unauthorized":null,!schemaReady?"FinalizationStorageUnavailable":null,order.Finalization is not null?"AlreadyFinal":null,hasOpen?"OpenFulfillment":null,lines.Any(x=>x.remaining!="0")?"RemainingCommitment":null,!closePolicy?"ApprovalContextRequired":null }.Where(x=>x is not null).ToArray();
            var decision=order.Finalization is null?null:new { state=order.Finalization.State.ToString(),actorId=order.Finalization.Actor.Value,occurredAt=order.Finalization.At,reason=order.Finalization.Reason };
            var view=new { orderId=id,version=material.Version,advisory=true,state=decision?.state ?? "Committed",finalization=decision,lines,terminationHistory=events,cancellation=new { canProceed=cancel.Length==0,blockers=cancel },closure=new { canProceed=close.Length==0,blockers=close } };
            await tx.CommitAsync(ct);return new("Success",view);
        } catch(OperationCanceledException) {throw;}catch(ArgumentException) {return new("InvalidInput");}catch(Exception) {return new("TechnicalFailure");}
    }
}
