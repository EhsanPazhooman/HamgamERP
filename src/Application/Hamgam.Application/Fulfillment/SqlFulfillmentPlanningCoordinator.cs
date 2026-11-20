using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Fulfillment;

// A null result means historical coverage is not established. Implementations
// must return every Good line, including explicit zeroes, under this transaction.
public interface ISalesTerminationCoverageReader
{
    Task<IReadOnlyDictionary<string,Quantity>?> ReadAsync(DbTransaction transaction,SalesOrderDraft order,CancellationToken ct);
}

public sealed class SqlFulfillmentPlanningCoordinator(SqlFulfillmentPlanStore fulfillment, ISalesDraftReferenceValidator references,
    ISalesTerminationCoverageReader? terminations) : IFulfillmentPlanningOwnerCoordinator
{
    public async Task<FulfillmentPlanningOwnerFacts?> ForCreateAsync(DbTransaction tx,CompanyId company,ActorId actor,SalesOrderId source,SalesOrderVersion version,CancellationToken ct)
    {
        var data=await LoadAsync(tx,company,source,null,ct);
        return data is null ? null : new(data.Value.Order,data.Value.Version,new FulfillmentId(Guid.NewGuid().ToString("N")),data.Value.Capacity);
    }

    public async Task<FulfillmentMaintenanceFacts?> ForMaintenanceAsync(DbTransaction tx,CompanyId company,ActorId actor,PlannedFulfillment plan,CancellationToken ct)
    {
        var data=await LoadAsync(tx,company,new(plan.SalesOrderId),plan.Id,ct);
        return data is null ? null : new(true,data.Value.Capacity);
    }

    public async Task<bool> ValidateAsync(DbTransaction tx,CompanyId company,PlannedFulfillment plan,CancellationToken ct)
    {
        if(plan.Company!=company || tx.Connection is not SqlConnection connection || tx.IsolationLevel!=IsolationLevel.Serializable) return false;
        var options=new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(connection).Options;
        await using var inventory=new InventoryDbContext(options);
        await inventory.Database.UseTransactionAsync(tx,ct);
        var owner=InternalIdentityKeyV1.Encode(company.Value); var warehouse=InternalIdentityKeyV1.Encode(plan.WarehouseId);
        if(!await inventory.Set<WarehouseRow>().AsNoTracking().AnyAsync(x=>x.CompanyKey==owner && x.Id==warehouse,ct)) return false;
        var data=await LoadAsync(tx,company,new(plan.SalesOrderId),plan.Id,ct);
        if(data is null) return false;
        try { _=PlannedFulfillment.Create(plan.Id,plan.BusinessNumber,company,plan.SalesOrderId,plan.WarehouseId,plan.Lines,data.Value.Capacity); return true; }
        catch(ArgumentException) { return false; }
        catch(InvalidOperationException) { return false; }
    }

    private async Task<(SalesOrderDraft Order,SalesOrderVersion Version,IReadOnlyList<PlanningCapacity> Capacity)?> LoadAsync(DbTransaction tx,CompanyId company,SalesOrderId source,FulfillmentId? exclude,CancellationToken ct)
    {
        if(terminations is null || tx.Connection is not SqlConnection connection || connection.State!=ConnectionState.Open || tx.IsolationLevel!=IsolationLevel.Serializable) return null;
        var options=new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(connection).Options;
        await using var sales=new SalesOrderPersistenceContext(options);
        await sales.Database.UseTransactionAsync(tx,ct);
        var id=InternalIdentityKeyV1.Encode(source.Value); var owner=InternalIdentityKeyV1.Encode(company.Value);
        if(!await sales.DraftHeaders.AsNoTracking().AnyAsync(x=>x.Id==id && x.Company==owner && x.State==1,ct)) return null;
        var material=await new SqlSalesDraftStore(sales,references).ReadSavedAsync(company,source,ct);
        var order=material.Order;
        if(order?.Commitment is null || string.IsNullOrWhiteSpace(material.Version)) return null;
        var terminated=await terminations.ReadAsync(tx,order,ct);
        if(terminated is null) return null;
        var history=await fulfillment.ReadPlanningHistoryAsync(tx,company,source.Value,exclude,ct);
        var goods=order.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good).ToArray();
        if(terminated.Count!=goods.Length || goods.Any(x=>!terminated.ContainsKey(x.Id.Value))) return null;
        var result=new List<PlanningCapacity>();
        foreach(var line in goods)
        {
            var term=terminated[line.Id.Value];
            var delivered=history.Delivered.SelectMany(x=>x.Lines).Where(x=>x.SalesOrderLineId==line.Id.Value).Select(x=>x.Quantity).ToArray();
            var open=history.Open.SelectMany(x=>x.Lines).Where(x=>x.SalesOrderLineId==line.Id.Value).Select(x=>x.Quantity).ToArray();
            if(term is null || term.Uom!=line.Quantity.Uom || term.Amount<0 || delivered.Concat(open).Any(x=>x.Uom!=line.Quantity.Uom || x.Amount<=0)) return null;
            var remaining=checked(line.Quantity.Amount-delivered.Sum(x=>x.Amount)-term.Amount);
            var allocated=open.Sum(x=>x.Amount);
            if(remaining<0 || allocated>remaining) return null;
            result.Add(new(source.Value,line.Id.Value,company,true,true,new(remaining,line.Quantity.Uom),new(allocated,line.Quantity.Uom)));
        }
        if(history.Delivered.SelectMany(x=>x.Lines).Any(x=>!goods.Any(g=>g.Id.Value==x.SalesOrderLineId)) || history.Open.SelectMany(x=>x.Lines).Any(x=>!goods.Any(g=>g.Id.Value==x.SalesOrderLineId))) return null;
        return (order,new(material.Version),result.AsReadOnly());
    }
}
