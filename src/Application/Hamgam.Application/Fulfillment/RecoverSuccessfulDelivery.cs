using System;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Fulfillment;

public sealed class RecoverSuccessfulDelivery(IEffectiveContextAccessor? contexts,IDeliveryAuthorizer? authorizer,FulfillmentDbContext db,SqlDeliveryOwnerCoordinator replay)
{
    public async ValueTask<DeliveryResult> ExecuteAsync(FulfillmentId? id,FulfillmentVersion? version,string? key,string? receiver,DateTimeOffset occurrence,CancellationToken ct=default)
    {
        if(contexts is null) return new(DeliveryCode.ContextUnavailable);
        try {
            var context=await contexts.GetAsync(ct);
            if(context?.Company is null || context.Actor is null) return new(DeliveryCode.ContextUnavailable);
            if(authorizer is null || !await authorizer.CanDeliverAsync(context,ct)) return new(DeliveryCode.Unauthorized);
            if(id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(receiver) || occurrence==default) return new(DeliveryCode.InvalidInput);
            if(db.Database.CurrentTransaction is not null || db.ChangeTracker.HasChanges()) return new(DeliveryCode.TechnicalFailure);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var result=await replay.BeginAsync(tx.GetDbTransaction(),context.Company,context.Actor,id,version,key,receiver,occurrence,ct);
            await tx.CommitAsync(ct); return result ?? new(DeliveryCode.UnknownOutcome);
        } catch(OperationCanceledException) { throw; } catch(Exception) { return new(DeliveryCode.TechnicalFailure); }
    }
}
