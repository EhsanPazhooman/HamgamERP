using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Persistence;
using Hamgam.Party.Contracts;
using Hamgam.Product.Contracts;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Visibility;

public interface IVisibilityAuthorizer { ValueTask<bool> CanReadSalesAttentionAsync(IEffectiveContext context,CancellationToken ct); ValueTask<bool> CanReadCustomerOrdersAsync(IEffectiveContext context,CancellationToken ct); ValueTask<bool> CanReadWarehouseAttentionAsync(IEffectiveContext context,CancellationToken ct); ValueTask<bool> CanReadManagementAsync(IEffectiveContext context,CancellationToken ct); ValueTask<bool> CanReadDeliveryAttentionAsync(IEffectiveContext context,CancellationToken ct); ValueTask<bool> CanReadOperationsAttentionAsync(IEffectiveContext context,CancellationToken ct); }
public sealed record VisibilityResult(string Code,object? View=null);
public sealed record SalesAttentionItem(string Situation,string ObjectType,string ObjectId,string BusinessNumber,string Stage,string Version,string? SalesOrderId,string[] SourceReferences,object? ActionReadiness=null);

// One serializable Sales-owner read; conditions are derived, never persisted.
public sealed class SqlSalesAttentionReader(SalesOrderPersistenceContext db,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,ISalesDraftAuthorizer? salesRead,ICustomerOrderReader customers,TimeProvider clock,ISalesOrderActionAuthorizer? actionAuthorization=null,ICustomerRelationshipStore? relationships=null,IProductStore? products=null,SqlCheckpointApprovalPolicy? approval=null)
{
    public async Task<VisibilityResult> DerivationLinkAsync(string id, CancellationToken ct)
    {
        var context = contexts is null ? null : await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null || visibility is null) return new("ContextUnavailable");
        if (!await visibility.CanReadCustomerOrdersAsync(context, ct)) return new("Unauthorized");
        try
        {
            var orderId = new CustomerOrderId(id);
            var company = InternalIdentityKeyV1.Encode(context.Company.Value);
            var source = InternalIdentityKeyV1.Encode(orderId.Value);
            var canReadSales = salesRead is not null && await salesRead.CanReadAsync(context, ct);
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var version = await db.Headers.AsNoTracking().Where(x => x.Company == company && x.Id == source)
                .Select(x => x.Version).SingleOrDefaultAsync(ct);
            if (version is null) return new("NotFound");
            // The source link is retained for every sales lifecycle state.
            var linked = await db.DraftHeaders.AsNoTracking().Where(x => x.Company == company && x.SourceOrder == source)
                .Select(x => new { x.Id, x.Number }).SingleOrDefaultAsync(ct);
            await tx.CommitAsync(ct);
            return new("Success", new
            {
                companyId = context.Company.Value,
                sourceOrderId = orderId.Value,
                version = Convert.ToBase64String(version),
                exists = linked is not null,
                salesOrder = linked is not null && canReadSales
                    ? new { id = InternalIdentityKeyV1.Decode(linked.Id), number = linked.Number }
                    : null
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (ArgumentException) { return new("InvalidInput"); }
        catch (Exception) { return new("TechnicalFailure"); }
    }

    public async Task<VisibilityResult> CustomerReadinessAsync(string id, CancellationToken ct)
    {
        if (contexts is null || visibility is null) return new("ContextUnavailable");
        var context = await contexts.GetAsync(ct);
        if (context?.Actor is null || context.Company is null) return new("ContextUnavailable");
        if (!await visibility.CanReadSalesAttentionAsync(context, ct) || !await visibility.CanReadCustomerOrdersAsync(context, ct))
            return new("Unauthorized");
        try
        {
            var orderId = new CustomerOrderId(id);
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var material = await new SqlCustomerOrderReader(db).FindAsync(context.Company, orderId, ct);
            if (material is null) return new("NotFound");
            var order = CustomerOrderReadMaterialMapper.Restore(material).Order;
            var readiness = await SalesActionReadiness.CustomerAsync(context, order, tx.GetDbTransaction(),
                actionAuthorization, relationships, products, approval, clock, ct);
            await tx.CommitAsync(ct);
            return new("Success", new { companyId = context.Company.Value, version = material.Version.OpaqueValue, readiness });
        }
        catch (OperationCanceledException) { throw; }
        catch (ArgumentException) { return new("InvalidInput"); }
        catch (Exception) { return new("TechnicalFailure"); }
    }

    public async Task<VisibilityResult> ReadAsync(string kind,int limit,string? cursor,CancellationToken ct=default)
    {
        if(contexts is null || visibility is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Actor is null || context.Company is null)return new("ContextUnavailable");
        if(!await visibility.CanReadSalesAttentionAsync(context,ct) || !await visibility.CanReadCustomerOrdersAsync(context,ct))return new("Unauthorized");
        if(kind is not ("all" or "undecided" or "accepted") || limit is <1 or >100)return new("InvalidInput");
        var cursorKind=kind=="all"?(byte)60:kind=="undecided"?(byte)61:(byte)62;
        if(!MasterCursor.TryDecode(cursor,cursorKind,context.Company,out var after))return new("InvalidInput");
        var canReadSales=salesRead is not null && await salesRead.CanReadAsync(context,ct);
        if(kind=="accepted" && !canReadSales)return new("Unauthorized");
        try {
            var start=clock.GetUtcNow();await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var source=await customers.ListAsync(context.Company,after is null?null:new CustomerOrderId(after),limit+1,ct);
            var scanned=source.Take(limit).ToArray();
            if(source.Count>limit+1 || scanned.Any(x=>x.Company!=context.Company) || scanned.Zip(scanned.Skip(1),(a,b)=>StringComparer.Ordinal.Compare(a.Id.Value,b.Id.Value)).Any(x=>x>=0))throw new InvalidOperationException("Invalid owner page.");
            var company=InternalIdentityKeyV1.Encode(context.Company.Value);var reader=new SqlCustomerOrderReader(db);var items=new System.Collections.Generic.List<SalesAttentionItem>();
            foreach(var order in scanned) {
                if(order.State==CustomerOrderState.Open && kind!="accepted") {
                    var material=await reader.FindAsync(context.Company,order.Id,ct);if(material is null || material.State!=CustomerOrderState.Open)throw new InvalidOperationException("Inconsistent source.");
                    var readiness=await SalesActionReadiness.CustomerAsync(context,order,tx.GetDbTransaction(),actionAuthorization,relationships,products,approval,clock,ct);
                    items.Add(new("Undecided","CustomerOrder",order.Id.Value,order.BusinessNumber.Value,"Open",material.Version.OpaqueValue,null,[order.Id.Value],readiness));
                } else if(order.State==CustomerOrderState.Accepted && kind!="undecided" && canReadSales) {
                    var id=InternalIdentityKeyV1.Encode(order.Id.Value);
                    var related=await db.DraftHeaders.AsNoTracking().Where(x=>x.Company==company && x.SourceOrder==id).ToArrayAsync(ct);
                    if(related.Length>1)throw new InvalidOperationException("Duplicate source order.");
                    if(related.Length==0 || related[0].State==0) {
                        var material=await reader.FindAsync(context.Company,order.Id,ct);if(material is null || material.State!=CustomerOrderState.Accepted)throw new InvalidOperationException("Inconsistent source.");
                        var salesId=related.Length==0?null:InternalIdentityKeyV1.Decode(related[0].Id);
                        items.Add(new("AcceptedButUncommitted","CustomerOrder",order.Id.Value,order.BusinessNumber.Value,"Accepted",material.Version.OpaqueValue,salesId,salesId is null?[order.Id.Value]:[order.Id.Value,salesId]));
                    }
                }
            }
            var next=source.Count>limit && scanned.Length>0?MasterCursor.Encode(cursorKind,context.Company,scanned[^1].Id.Value):null;
            await tx.CommitAsync(ct);
            return new("Success",new {items=items.ToArray(),nextCursor=next,hasMore=next is not null,scanned=scanned.Length,coverage=canReadSales?"SalesAttentionPage":"UndecidedOnly",partialVisibility=!canReadSales,asOf=clock.GetUtcNow(),readStartedAt=start,freshness="LiveSourceRead",advisory=true});
        } catch(OperationCanceledException){throw;} catch(ArgumentException){return new("InvalidInput");} catch(Exception){return new("TechnicalFailure");}
    }
}
