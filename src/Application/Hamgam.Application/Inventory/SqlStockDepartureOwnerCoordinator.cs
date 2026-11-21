using System;
using System.Collections.Generic;
using System.Data.Common;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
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

public sealed class SqlStockDepartureOwnerCoordinator(InventoryDbContext inventory,SqlStockDepartureReplay replay,SqlCheckpointReservationPolicy policy,ISalesDraftReferenceValidator salesReferences,ISalesTerminationCoverageReader salesCoverage) : IStockDepartureOwnerCoordinator
{
    public Task<DepartureResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,string key,string warehouse,Quantity quantity,DateTimeOffset occurrence,IReadOnlyList<ReservationConsumption> mapping,CancellationToken ct)
        => replay.BeginAsync(tx,company,actor,fulfillment,line,version,key,warehouse,quantity,occurrence,mapping,ct);

    public async Task<DepartureOwnerFacts?> LoadAsync(DbTransaction tx,CompanyId company,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,CancellationToken ct)
    {
        if(inventory.Database.CurrentTransaction?.GetDbTransaction()!=tx || tx.Connection is null) throw new InvalidOperationException("Inventory transaction is unavailable.");
        var connection=tx.Connection;
        await using var fulfillmentDb=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer(connection).Options);
        await fulfillmentDb.Database.UseTransactionAsync(tx,ct);
        var material=await new SqlFulfillmentPlanStore(fulfillmentDb).ReadForDepartureAsync(tx,company,fulfillment,line,version.OpaqueValue,null,ct);
        if(material is null) return null;
        await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options);
        await sales.Database.UseTransactionAsync(tx,ct);
        var order=await new SqlSalesDraftStore(sales,salesReferences).ReadSavedAsync(company,new SalesOrderId(material.Fulfillment.SalesOrderId),ct);
        if(order.Order?.Commitment is null || order.Order.Finalization is not null || await salesCoverage.ReadAsync(tx,order.Order,ct) is null) return null;
        var source=order.Order?.Commitment?.Lines.SingleOrDefault(x=>x.Id.Value==material.Line.SalesOrderLineId);
        SqlFulfillmentDepartureCoordinator.ValidateCommittedLine(material.Line,source,null);
        await using var products=new ProductDbContext(new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer(connection).Options);
        await products.Database.UseTransactionAsync(tx,ct);
        var product=await new EfProductStore(products).FindAsync(company,new ProductId(source!.Product.Value),ct);
        if(product?.Kind!=ProductKind.Good) return null;
        var owner=InternalIdentityKeyV1.Encode(company.Value); var warehouse=InternalIdentityKeyV1.Encode(material.Fulfillment.WarehouseId); var good=InternalIdentityKeyV1.Encode(source.Product.Value);
        if(!await inventory.Set<WarehouseRow>().AsNoTracking().AnyAsync(x=>x.CompanyKey==owner && x.Id==warehouse,ct)) return null;
        var stock=await inventory.OnHand.FromSqlInterpolated($"SELECT * FROM [inventory].[OnHand] WITH (UPDLOCK,HOLDLOCK) WHERE [Company] = {owner} AND [Warehouse] = {warehouse} AND [Good] = {good}").AsNoTracking().SingleOrDefaultAsync(ct);
        if(stock is null || !stock.Uom.SequenceEqual(InternalIdentityKeyV1.Encode(source.Quantity.Uom.Value))) return null;
        if(stock.AmountBits.Length!=16) throw new InvalidOperationException("Invalid on-hand storage.");
        using var reader=new BinaryReader(new MemoryStream(stock.AmountBits));
        var onHand=new Quantity(new decimal([reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32()]),source.Quantity.Uom);
        var history=await new SqlStockDepartureStore(inventory).ReadFulfillmentHistoryAsync(tx,company,fulfillment.Value,ct);
        var departed=history.Where(x=>x.LineId==line.Value).ToArray();
        if(departed.Any(x=>x.GoodId!=source.Product.Value || x.WarehouseId!=material.Fulfillment.WarehouseId || x.Quantity.Uom!=source.Quantity.Uom)) throw new InvalidOperationException("Inconsistent departure provenance.");
        var cp01=await policy.ReadAsync(tx,company,ct);
        if(cp01 is null) return null;
        return new(company,fulfillment,line,source.Product.Value,material.Fulfillment.WarehouseId,true,material.Line.Quantity,
            new Quantity(departed.Sum(x=>x.Quantity.Amount),source.Quantity.Uom),onHand,cp01,null,new StockDepartureId(Guid.NewGuid().ToString("N")),
            OwnerVersion:material.Version,SalesOrderId:material.Fulfillment.SalesOrderId,SalesOrderLineId:material.Line.SalesOrderLineId);
    }
    public async Task<FulfillmentVersion?> ApplyAsync(DbTransaction tx,CompanyId company,ActorId actor,DepartureOwnerFacts facts,StockDeparture departure,CancellationToken ct)
    {
        if(tx.Connection is null || facts.OwnerVersion is null || facts.Company!=company || departure.Actor!=actor) return null;
        await using var db=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer(tx.Connection).Options);
        await db.Database.UseTransactionAsync(tx,ct);
        return new(await new SqlFulfillmentPlanStore(db).MarkDepartureInProgressAsync(tx,company,facts.Fulfillment,facts.Line,facts.OwnerVersion,facts.WarehouseId,ct));
    }
    public Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,string key,string warehouse,Quantity quantity,DateTimeOffset occurrence,IReadOnlyList<ReservationConsumption> mapping,StockDeparture departure,FulfillmentVersion resultVersion,CancellationToken ct)
        => replay.CompleteAsync(tx,company,actor,fulfillment,line,version,key,warehouse,quantity,occurrence,mapping,departure,resultVersion,ct);
}
