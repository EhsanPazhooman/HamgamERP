using System;
using System.Data;
using System.Data.Common;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Persistence;
using Hamgam.Inventory.Domain;
using Hamgam.Application.Inventory;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Fulfillment;

// The delegated owner still establishes replay, numbering, destination, Product and
// Inventory history completeness. This coordinator obtains actual departure facts
// from Inventory under the Fulfillment transaction; it does not commit either owner.
public sealed class SqlFulfillmentDeliveryCoordinator(IFulfillmentDeliveryCoordinator owner,ISalesDraftReferenceValidator salesReferences,IFulfillmentDestinationCompleteness? completeness=null) : IFulfillmentDeliveryCoordinator
{
    public Task<DeliveryResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string receiver,DateTimeOffset occurrence,CancellationToken ct)
        =>owner.BeginAsync(tx,company,actor,id,version,key,receiver,occurrence,ct);

    public async Task<FulfillmentDeliveryOwnerMaterial?> LoadAsync(DbTransaction tx,CompanyId company,ActorId actor,PlannedFulfillment plan,CancellationToken ct)
    {
        if(plan.Company!=company || tx.Connection is not SqlConnection connection || connection.State!=ConnectionState.Open || tx.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("An open same-company serializable transaction is required.");
        // Sales owns the immutable commitment snapshot. Enlist its context in
        // the same transaction rather than trusting current Product master data.
        await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options);
        await sales.Database.UseTransactionAsync(tx,ct);
        if(!ReferenceEquals(sales.Database.GetDbConnection(),connection) || !ReferenceEquals(sales.Database.CurrentTransaction?.GetDbTransaction(),tx))
            throw new InvalidOperationException("Sales failed to enlist in the Fulfillment transaction.");
        var source=await new SqlSalesDraftStore(sales,salesReferences).ReadSavedAsync(company,new SalesOrderId(plan.SalesOrderId),ct);
        if(source.Order?.Commitment is null || source.Order.Company!=company || source.Order.Id.Value!=plan.SalesOrderId)
            throw new InvalidOperationException("Authoritative Sales commitment is unavailable.");
        if(plan.Destination is null || completeness is null || await completeness.IsCompleteAsync(plan.Destination,ct)!=true) return null;
        var supplied=await owner.LoadAsync(tx,company,actor,plan,ct);
        if(supplied is null) return null;
        if(supplied.Facts.Company!=company || supplied.Facts.Fulfillment!=plan.Id || !supplied.Facts.InProgress || supplied.Facts.HasDelivery)
            throw new InvalidOperationException("Inconsistent delivery owner facts.");
        await using var inventory=new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(connection).Options);
        await inventory.Database.UseTransactionAsync(tx,ct);
        if(!ReferenceEquals(inventory.Database.GetDbConnection(),connection) || !ReferenceEquals(inventory.Database.CurrentTransaction?.GetDbTransaction(),tx))
            throw new InvalidOperationException("Inventory failed to enlist in the Fulfillment transaction.");
        var departures=await new SqlStockDepartureStore(inventory).ReadFulfillmentHistoryAsync(tx,company,plan.Id.Value,ct);
        ValidateCommittedProvenance(plan,source.Order.Commitment.Lines,departures);
        var lines=MapDepartureFacts(company,plan,departures);
        return supplied with { Facts=supplied.Facts with { Lines=lines,Destination=StoredHistoricalDestinationAuthority.Capture(plan.Destination) } };
    }

    internal static void ValidateCommittedProvenance(PlannedFulfillment plan,IReadOnlyList<CommittedSalesLine> committed,IReadOnlyList<StockDeparture> departures)
    {
        foreach(var line in plan.Lines)
        {
            var source=committed.SingleOrDefault(x=>x.Id.Value==line.SalesOrderLineId);
            if(source is null || source.ProductKind!=CommittedProductKind.Good || source.Quantity.Uom!=line.Quantity.Uom || line.Quantity.Amount>source.Quantity.Amount ||
                departures.Any(d=>d.LineId==line.Id.Value && (d.GoodId!=source.Product.Value || d.Quantity.Uom!=source.Quantity.Uom)))
                throw new InvalidOperationException("Fulfillment or departure does not match the committed Sales line.");
        }
    }

    internal static IReadOnlyList<DeliverySourceLine> MapDepartureFacts(CompanyId company,PlannedFulfillment plan,IReadOnlyList<StockDeparture> departures)
    {
        if(plan.Company!=company || departures.Any(x=>x.Company!=company || x.FulfillmentId!=plan.Id.Value || x.WarehouseId!=plan.WarehouseId || !plan.Lines.Any(l=>l.Id.Value==x.LineId)))
            throw new InvalidOperationException("Departure history does not match the Fulfillment.");
        var lines=plan.Lines.Select(line=> {
            var facts=departures.Where(x=>x.LineId==line.Id.Value).ToArray();
            if(facts.Any(x=>x.Quantity.Uom!=line.Quantity.Uom || x.Quantity.Amount<=0) || facts.Select(x=>x.GoodId).Distinct(StringComparer.Ordinal).Skip(1).Any())
                throw new InvalidOperationException("Departure line provenance is inconsistent.");
            return new DeliverySourceLine(line.Id,line.SalesOrderLineId,line.Quantity,new Quantity(facts.Sum(x=>x.Quantity.Amount),line.Quantity.Uom));
        }).ToArray();
        return Array.AsReadOnly(lines);
    }

    public async Task<bool> ValidateAsync(DbTransaction tx,CompanyId company,PlannedFulfillment plan,SuccessfulDelivery delivery,CancellationToken ct)
    {
        if(plan.Destination is null || completeness is null || await completeness.IsCompleteAsync(plan.Destination,ct)!=true ||
           !StoredHistoricalDestinationAuthority.Capture(plan.Destination).Content.SequenceEqual(delivery.Destination.Content)) return false;
        return await owner.ValidateAsync(tx,company,plan,delivery,ct);
    }
    public Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string receiver,DateTimeOffset occurrence,SqlDeliveryMaterial material,FulfillmentVersion resultVersion,CancellationToken ct)
        =>owner.CompleteAsync(tx,company,actor,id,version,key,receiver,occurrence,material,resultVersion,ct);
}
