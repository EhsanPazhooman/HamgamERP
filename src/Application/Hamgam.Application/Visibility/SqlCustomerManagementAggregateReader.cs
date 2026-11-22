using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Visibility;

// Company-scoped Sales-owner aggregate. Counts are computed in SQL rather than
// materializing Customer Orders. The corresponding detail pages use the same
// Sales attention reader and its authorization and cursor contract.
public sealed class SqlCustomerManagementAggregateReader(SalesOrderPersistenceContext db,SqlSalesAttentionReader attention,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,ISalesDraftAuthorizer? salesRead,TimeProvider clock)
{
    public async Task<VisibilityResult> ReadAsync(CancellationToken ct=default)
    {
        if(contexts is null || visibility is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(!await visibility.CanReadManagementAsync(context,ct) || !await visibility.CanReadSalesAttentionAsync(context,ct) || !await visibility.CanReadCustomerOrdersAsync(context,ct))return new("Unauthorized");
        var canReadSales=salesRead is not null && await salesRead.CanReadAsync(context,ct);var started=clock.GetUtcNow();
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company.Value);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var undecided=await db.Headers.AsNoTracking().LongCountAsync(x=>x.Company==company && x.State==(int)CustomerOrderState.Open,ct);
            long? accepted=null;
            if(canReadSales)accepted=await db.Headers.AsNoTracking().LongCountAsync(x=>x.Company==company && x.State==(int)CustomerOrderState.Accepted && !db.DraftHeaders.Any(s=>s.Company==company && s.SourceOrder==x.Id && s.State!=0),ct);
            await tx.CommitAsync(ct);
            return new("Success",new {coverage=canReadSales?"Complete":"Partial",scope="AuthorizedCompanyCustomerOrders",source="SalesCustomerOrderOwner",sourceReadsAtomic=true,readStartedAt=started,asOf=clock.GetUtcNow(),undecided,acceptedButUncommitted=accepted,acceptedCoverage=canReadSales?"Complete":"Unauthorized",advisory=true});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("TechnicalFailure");}
    }
    public async Task<VisibilityResult> DrillThroughAsync(string category,int limit,string? cursor,CancellationToken ct=default)
    {
        if(contexts is null || visibility is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(!await visibility.CanReadManagementAsync(context,ct))return new("Unauthorized");
        var filter=category switch {"Undecided"=>"undecided","AcceptedButUncommitted"=>"accepted",_=>null};
        if(filter is null)return new("InvalidInput");
        return await attention.ReadAsync(filter,limit,cursor,ct);
    }
}
