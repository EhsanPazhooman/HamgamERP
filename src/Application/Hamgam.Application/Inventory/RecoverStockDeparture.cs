using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Inventory;

public sealed class RecoverStockDeparture(IEffectiveContextAccessor? contexts,IDepartureAuthorizer? authorizer,InventoryDbContext db,SqlStockDepartureReplay replay)
{
    public async ValueTask<DepartureResult> ExecuteAsync(FulfillmentId? fulfillment,FulfillmentLineId? line,FulfillmentVersion? version,string? key,string? warehouse,Quantity? quantity,DateTimeOffset occurrence,IReadOnlyList<ReservationConsumption>? mapping,CancellationToken ct=default)
    {
        if(contexts is null) return new(DepartureCode.ContextUnavailable);
        try {
            var context=await contexts.GetAsync(ct);
            if(context?.Company is null || context.Actor is null) return new(DepartureCode.ContextUnavailable);
            if(authorizer is null || !await authorizer.CanDepartAsync(context,ct)) return new(DepartureCode.Unauthorized);
            if(fulfillment is null || line is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(warehouse) || quantity is null || quantity.Amount<=0 || occurrence==default || mapping is null) return new(DepartureCode.InvalidInput);
            if(db.Database.CurrentTransaction is not null || db.ChangeTracker.HasChanges()) return new(DepartureCode.TechnicalFailure);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var result=await replay.BeginAsync(tx.GetDbTransaction(),context.Company,context.Actor,fulfillment,line,version,key,warehouse,quantity,occurrence,mapping,ct);
            await tx.CommitAsync(ct);
            return result ?? new(DepartureCode.UnknownOutcome);
        } catch(OperationCanceledException) { throw; } catch(Exception) { return new(DepartureCode.TechnicalFailure); }
    }
}
