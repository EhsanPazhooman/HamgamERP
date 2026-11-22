using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Security;
using Hamgam.Application.Party;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Sales;

// Recovery only reads the durable original outcome. A missing record never
// starts a new Commitment, even when the original transaction rolled back.
public sealed class RecoverSalesCommitment(IEffectiveContextAccessor? contexts,ICommitSalesOrderAuthorizer? authorizer,
    SalesOrderPersistenceContext db,ISalesMaterialReplayStore? replay)
{
    public async ValueTask<CommitSalesOrderResult> ExecuteAsync(SalesOrderId? id,SalesOrderVersion? version,string? key,CancellationToken ct=default)
    {
        if(contexts is null) return new(CommitSalesOrderCode.ContextUnavailable);
        try {
            var context=await contexts.GetAsync(ct);
            if(context?.Company is null || context.Actor is null) return new(CommitSalesOrderCode.ContextUnavailable);
            if(authorizer is null || !await authorizer.CanCommitAsync(context,ct)) return new(CommitSalesOrderCode.Unauthorized);
            if(id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key)) return new(CommitSalesOrderCode.InvalidInput);
            if(replay is null || db.Database.CurrentTransaction is not null || db.ChangeTracker.HasChanges()) return new(CommitSalesOrderCode.TechnicalFailure);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var outcome=await replay.BeginAsync(tx.GetDbTransaction(),SalesMaterialAction.Commit,context.Company,context.Actor,id.Value,version.OpaqueValue,key,ct);
            await tx.CommitAsync(ct);
            return outcome.Status switch {
                SalesMaterialReplayStatus.Replay when outcome.Order?.Id==id && outcome.Order.Company==context.Company && outcome.Order.Commitment?.Actor==context.Actor && outcome.Version is not null => new(CommitSalesOrderCode.Success,outcome.Order,true,outcome.Version),
                SalesMaterialReplayStatus.Conflict => new(CommitSalesOrderCode.IdempotencyConflict),
                SalesMaterialReplayStatus.InProgress => new(CommitSalesOrderCode.InProgress),
                _ => new(CommitSalesOrderCode.UnknownOutcome) };
        } catch(OperationCanceledException) { throw; } catch(Exception) { return new(CommitSalesOrderCode.TechnicalFailure); }
    }
}
