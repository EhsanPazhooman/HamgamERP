using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Domain;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Inventory;

// The delegated binding supplies approved replay, Sales/Product and CP-01 facts.
// Its ApplyAsync is not called: Inventory owns stock/reservation writes and this
// coordinator delegates the state transition to Fulfillment. It is suitable only
// when the delegated binding has no other mandatory write effects.
public sealed class SqlFulfillmentDepartureCoordinator(IStockDepartureOwnerCoordinator owner,IFulfillmentDestinationCompleteness completeness,ISalesDraftReferenceValidator salesReferences,IFulfillmentInventoryReservationAuthority reservations) : IStockDepartureOwnerCoordinator
{
    public Task<DepartureResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,string key,string warehouse,Quantity quantity,DateTimeOffset occurrence,IReadOnlyList<ReservationConsumption> mapping,CancellationToken ct)
        => owner.BeginAsync(tx,company,actor,fulfillment,line,version,key,warehouse,quantity,occurrence,mapping,ct);

    public async Task<DepartureOwnerFacts?> LoadAsync(DbTransaction tx,CompanyId company,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,CancellationToken ct)
    {
        await using var db=CreateContext(tx);
        await db.Database.UseTransactionAsync(tx,ct);
        if(!ReferenceEquals(db.Database.CurrentTransaction?.GetDbTransaction(),tx)) throw new InvalidOperationException("Fulfillment failed to enlist.");
        // Acquire Fulfillment header and source locks before delegated owners or
        // Inventory, matching the cancellation path's business-resource order.
        var material=await new SqlFulfillmentPlanStore(db).ReadForDepartureAsync(tx,company,fulfillment,line,version.OpaqueValue,null,ct);
        if(material is null) return null;
        // An empty Reservations table is not evidence that Inventory owns the
        // complete reservation history for this Fulfillment.
        if(!await reservations.IsAuthoritativeAsync(tx,company,fulfillment,ct))
            throw new InvalidOperationException("Inventory reservation authority is unavailable.");
        var connection=tx.Connection!;
        await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options);
        await sales.Database.UseTransactionAsync(tx,ct);
        if(!ReferenceEquals(sales.Database.GetDbConnection(),connection) || !ReferenceEquals(sales.Database.CurrentTransaction?.GetDbTransaction(),tx)) throw new InvalidOperationException("Sales failed to enlist.");
        var committed=await new SqlSalesDraftStore(sales,salesReferences).ReadSavedAsync(company,new SalesOrderId(material.Fulfillment.SalesOrderId),ct);
        var sourceLine=committed.Order?.Commitment?.Lines.SingleOrDefault(x=>x.Id.Value==material.Line.SalesOrderLineId);
        if(committed.Order?.Company!=company) throw new InvalidOperationException("Sales commitment company mismatch.");
        ValidateCommittedLine(material.Line,sourceLine,null);
        var source=await owner.LoadAsync(tx,company,fulfillment,line,version,ct);
        if(source is null || source.Company!=company || source.Fulfillment!=fulfillment || source.Line!=line) return null;
        if(material.Line.Quantity!=source.Allocated || !StringComparer.Ordinal.Equals(material.Fulfillment.SalesOrderId,source.SalesOrderId) ||
            !StringComparer.Ordinal.Equals(material.Line.SalesOrderLineId,source.SalesOrderLineId) || !StringComparer.Ordinal.Equals(material.Fulfillment.WarehouseId,source.WarehouseId))
            throw new InvalidOperationException("Fulfillment source or allocation changed.");
        if(string.IsNullOrWhiteSpace(source.GoodId)) throw new InvalidOperationException("Departure Good is unavailable.");
        ValidateCommittedLine(material.Line,sourceLine,source.GoodId);
        bool? ready=material.Fulfillment.Destination is null ? false : await completeness.IsCompleteAsync(material.Fulfillment.Destination,ct);
        return source with { DestinationReady=ready,OwnerVersion=material.Version };
    }

    internal static void ValidateCommittedLine(FulfillmentAllocation line,CommittedSalesLine? source,string? goodId)
    {
        if(source is null || source.ProductKind!=CommittedProductKind.Good || source.Id.Value!=line.SalesOrderLineId ||
            source.Quantity.Uom!=line.Quantity.Uom || line.Quantity.Amount>source.Quantity.Amount ||
            (goodId is not null && !StringComparer.Ordinal.Equals(goodId,source.Product.Value)))
            throw new InvalidOperationException("Fulfillment line does not match an effective Good commitment.");
    }

    public async Task<FulfillmentVersion?> ApplyAsync(DbTransaction tx,CompanyId company,ActorId actor,DepartureOwnerFacts facts,StockDeparture departure,CancellationToken ct)
    {
        if(facts.Company!=company || facts.OwnerVersion is null || facts.DestinationReady!=true || departure.Company!=company ||
            departure.FulfillmentId!=facts.Fulfillment.Value || departure.LineId!=facts.Line.Value || departure.WarehouseId!=facts.WarehouseId || departure.Actor!=actor)
            throw new InvalidOperationException("Inconsistent Fulfillment departure facts.");
        await using var db=CreateContext(tx);
        await db.Database.UseTransactionAsync(tx,ct);
        if(!ReferenceEquals(db.Database.CurrentTransaction?.GetDbTransaction(),tx)) throw new InvalidOperationException("Fulfillment failed to enlist.");
        var result=await new SqlFulfillmentPlanStore(db).MarkDepartureInProgressAsync(tx,company,facts.Fulfillment,facts.Line,facts.OwnerVersion,facts.WarehouseId,ct);
        return new(result);
    }

    public Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,string key,string warehouse,Quantity quantity,DateTimeOffset occurrence,IReadOnlyList<ReservationConsumption> mapping,StockDeparture departure,FulfillmentVersion resultVersion,CancellationToken ct)
        => owner.CompleteAsync(tx,company,actor,fulfillment,line,version,key,warehouse,quantity,occurrence,mapping,departure,resultVersion,ct);

    private static FulfillmentDbContext CreateContext(DbTransaction tx)
    {
        if(tx.Connection is not SqlConnection connection || connection.State!=ConnectionState.Open || tx.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("An open serializable SQL transaction is required.");
        return new(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer(connection).Options);
    }
}
