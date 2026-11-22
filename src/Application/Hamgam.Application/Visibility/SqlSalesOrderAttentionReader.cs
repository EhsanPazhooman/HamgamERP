using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Visibility;

// Paginates Sales-owned objects only; cross-owner execution facts are read separately.
public sealed class SqlSalesOrderAttentionReader(SalesOrderPersistenceContext db,SqlSalesDraftStore drafts,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,ISalesDraftAuthorizer? salesRead,TimeProvider clock)
{
    public async Task<VisibilityResult> ReadAsync(string state,int limit,string? cursor,CancellationToken ct=default)
    {
        if(contexts is null || visibility is null || salesRead is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Actor is null || context.Company is null)return new("ContextUnavailable");
        if(!await visibility.CanReadSalesAttentionAsync(context,ct) || !await salesRead.CanReadAsync(context,ct))return new("Unauthorized");
        if(state is not ("all" or "draft" or "committed" or "cancelled" or "closed") || limit is <1 or >100)return new("InvalidInput");
        var kind=state switch {"all"=>(byte)63,"draft"=>(byte)64,"committed"=>(byte)65,"cancelled"=>(byte)66,_=>(byte)67};
        if(!MasterCursor.TryDecode(cursor,kind,context.Company,out var after))return new("InvalidInput");
        try {
            var start=clock.GetUtcNow();var owner=InternalIdentityKeyV1.Encode(context.Company.Value);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var limitPlusOne=limit+1;
            var query=after is null
                ? db.DraftHeaders.FromSqlInterpolated($"SELECT TOP ({limitPlusOne}) * FROM [sales].[SalesOrders] WHERE [Company] = {owner} ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]")
                : PageAfter(owner,InternalIdentityKeyV1.Encode(after),limitPlusOne);
            var rows=await query.AsNoTracking().ToArrayAsync(ct);var scanned=rows.Take(limit).ToArray();
            var items=new System.Collections.Generic.List<object>();
            foreach(var header in scanned) {
                if(header.State is <0 or >3)throw new InvalidOperationException("Unknown Sales state.");
                var current=header.State switch {0=>"draft",1=>"committed",2=>"cancelled",_=>"closed"};if(state!="all" && state!=current)continue;
                var id=InternalIdentityKeyV1.Decode(header.Id);var saved=await drafts.ReadSavedAsync(context.Company,new SalesOrderId(id),ct);
                if(saved.Order is null || string.IsNullOrWhiteSpace(saved.Version) || saved.Order.Company!=context.Company)throw new InvalidOperationException("Invalid Sales source.");
                var order=saved.Order;
                items.Add(new {objectType="SalesOrder",objectId=id,businessNumber=order.BusinessNumber.Value,stage=current,version=saved.Version,sourceCustomerOrderId=order.Source?.Value,hasCommitment=order.Commitment is not null,sourceReferences=order.Source is null?new[]{id}:new[]{id,order.Source.Value},execution="NotLoaded"});
            }
            var next=rows.Length>limit && scanned.Length>0?MasterCursor.Encode(kind,context.Company,InternalIdentityKeyV1.Decode(scanned[^1].Id)):null;
            await tx.CommitAsync(ct);return new("Success",new {items=items.ToArray(),nextCursor=next,hasMore=next is not null,scanned=scanned.Length,coverage="SalesOrderPage",partialVisibility=true,asOf=clock.GetUtcNow(),readStartedAt=start,freshness="LiveSourceRead",advisory=true});
        } catch(OperationCanceledException){throw;} catch(ArgumentException){return new("InvalidInput");} catch(Exception){return new("TechnicalFailure");}
    }
    private IQueryable<SalesDraftHeader> PageAfter(byte[] company,byte[] encoded,int limit)
    {
        var key=encoded.AsSpan(2).ToArray();var length=encoded.Length;
        return db.DraftHeaders.FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [sales].[SalesOrders] WHERE [Company] = {company} AND (SUBSTRING([Id], 3, 256) > {key} OR (SUBSTRING([Id], 3, 256) = {key} AND DATALENGTH([Id]) > {length})) ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]");
    }
}
