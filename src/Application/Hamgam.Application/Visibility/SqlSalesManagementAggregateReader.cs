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

// Sales-owner object counts. Quantity aggregation requires the separately
// encoded line facts and is deliberately unavailable in this projection.
public sealed class SqlSalesManagementAggregateReader(SalesOrderPersistenceContext db,SqlSalesOrderAttentionReader attention,IEffectiveContextAccessor? contexts,IVisibilityAuthorizer? visibility,ISalesDraftAuthorizer? salesRead,TimeProvider clock)
{
    public async Task<VisibilityResult> ReadAsync(CancellationToken ct=default)
    {
        if(contexts is null || visibility is null || salesRead is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Actor is null || context.Company is null)return new("ContextUnavailable");
        if(!await visibility.CanReadManagementAsync(context,ct) || !await visibility.CanReadSalesAttentionAsync(context,ct) || !await salesRead.CanReadAsync(context,ct))return new("Unauthorized");
        try {
            var start=clock.GetUtcNow();var company=InternalIdentityKeyV1.Encode(context.Company.Value);await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var states=await db.DraftHeaders.AsNoTracking().Where(x=>x.Company==company).GroupBy(x=>x.State).Select(g=>new {State=g.Key,Count=g.LongCount()}).ToArrayAsync(ct);
            var sources=await db.DraftHeaders.AsNoTracking().Where(x=>x.Company==company).GroupBy(x=>x.SourceKind).Select(g=>new {Kind=g.Key,Count=g.LongCount()}).ToArrayAsync(ct);
            var finals=await db.Finalizations.AsNoTracking().Where(x=>x.Company==company).GroupBy(x=>x.State).Select(g=>new {State=g.Key,Count=g.LongCount()}).ToArrayAsync(ct);
            if(states.Any(x=>x.State<0 || x.State>3) || sources.Any(x=>x.Kind<0 || x.Kind>1) || finals.Any(x=>x.State!=(int)SalesFinalState.Cancelled && x.State!=(int)SalesFinalState.Closed))throw new InvalidOperationException("Unknown Sales source fact.");
            long State(int state)=>states.SingleOrDefault(x=>x.State==state)?.Count ?? 0;long Source(int kind)=>sources.SingleOrDefault(x=>x.Kind==kind)?.Count ?? 0;long Final(SalesFinalState state)=>finals.SingleOrDefault(x=>x.State==(int)state)?.Count ?? 0;
            var cancelled=Final(SalesFinalState.Cancelled);var closed=Final(SalesFinalState.Closed);
            if(State(2)!=cancelled || State(3)!=closed)throw new InvalidOperationException("Sales finalization sources disagree.");
            await tx.CommitAsync(ct);return new("Success",new {coverage="Partial",scope="AuthorizedCompanySalesObjects",sourceReadsAtomic=true,readStartedAt=start,asOf=clock.GetUtcNow(),direct=Source(0),derived=Source(1),draft=State(0),committedOpen=State(1),cancelled,closed,quantityCoverage="Unavailable",quantityReason="RequiresProductUnitOwnerFacts",advisory=true});
        }catch(OperationCanceledException){throw;}catch(Exception){return new("TechnicalFailure");}
    }
    public async Task<VisibilityResult> DrillThroughAsync(string stage,int limit,string? cursor,CancellationToken ct=default)
    {
        if(contexts is null || visibility is null)return new("ContextUnavailable");var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");if(!await visibility.CanReadManagementAsync(context,ct))return new("Unauthorized");
        if(stage is not ("draft" or "committed" or "cancelled" or "closed"))return new("InvalidInput");
        return await attention.ReadAsync(stage,limit,cursor,ct);
    }
}
