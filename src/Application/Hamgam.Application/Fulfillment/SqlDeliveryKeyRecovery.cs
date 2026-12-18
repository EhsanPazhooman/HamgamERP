using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Fulfillment;
public sealed record DeliveryKeyRecoveryResult(string Code,DeliveryResult? Outcome=null,JsonElement? OriginalRequest=null);

// Replay committed evidence or close an unused key under the same lock as the writer.
public sealed class SqlDeliveryKeyRecovery(FulfillmentDbContext db,SqlDeliveryOwnerCoordinator owner,IEffectiveContextAccessor? contexts,IDeliveryAuthorizer? authorization,TimeProvider? clock = null)
{
    public async Task<DeliveryKeyRecoveryResult> ReadAsync(string target,string key,CancellationToken ct=default,bool closeUnused=false)
    {
        var stagingClosure = false;
        try {
            if(contexts is null || authorization is null)return new("ContextUnavailable");
            var context=await contexts.GetAsync(ct);
            if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
            if(!await authorization.CanDeliverAsync(context,ct))return new("Unauthorized");
            if(string.IsNullOrWhiteSpace(target) || string.IsNullOrWhiteSpace(key) || key.Length>200)return new("InvalidInput");
            if(db.Database.CurrentTransaction is not null || db.ChangeTracker.HasChanges())return new("TechnicalFailure");

            var id=new FulfillmentId(target);var company=InternalIdentityKeyV1.Encode(context.Company.Value);var keyBytes=SqlDeliveryOwnerCoordinator.KeyBytes(context.Actor,key);var hash=SHA256.HashData(keyBytes);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var sql=tx.GetDbTransaction();
            if(!await SqlDeliveryOwnerCoordinator.LockKeyAsync(sql,context.Company,keyBytes,ct)) return new("InProgress");
            var row=await db.DeliveryRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.KeyHash==hash,ct);
            if(row is null)
            {
                var closed=await owner.ReadClosedAsync(company,hash,keyBytes,id,ct);
                if(closed is not null) return new(closed.Code.ToString());
                if(!closeUnused) return new("UnknownOutcome");
                var fulfillment=InternalIdentityKeyV1.Encode(id.Value);
                if(!await db.Plans.AsNoTracking().AnyAsync(x=>x.Company==company && x.Id==fulfillment,ct)) return new("NotFound");
                stagingClosure = true;
                db.ClosedDeliveryKeys.Add(new()
                {
                    Company=company, KeyHash=hash, KeyBytes=keyBytes, FulfillmentId=fulfillment,
                    ClosedAt=(clock ?? TimeProvider.System).GetUtcNow()
                });
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return new("NotApplied");
            }
            if(!row.KeyBytes.SequenceEqual(keyBytes))return new("IdempotencyConflict");
            using var original=JsonDocument.Parse(row.RequestBytes);var root=original.RootElement;
            if(!root.TryGetProperty("fulfillment",out var reference) || reference.GetString()!=target || !root.TryGetProperty("version",out var version) || string.IsNullOrWhiteSpace(version.GetString()) || !root.TryGetProperty("receiver",out var receiver) || string.IsNullOrWhiteSpace(receiver.GetString()) || !root.TryGetProperty("occurrence",out var at) || !DateTimeOffset.TryParse(at.GetString(),CultureInfo.InvariantCulture,DateTimeStyles.None,out var occurrence))return new("UnknownOutcome");
            var outcome=await owner.ReplayAsync(sql,context.Company,context.Actor,id,new(version.GetString()!),key,receiver.GetString()!,occurrence,row,ct);
            if(outcome?.Code!=DeliveryCode.Success || !outcome.Replayed || outcome.Delivery is null || outcome.Document is null || outcome.Version is null)return new("UnknownOutcome");
            await tx.CommitAsync(ct);return new("Success",outcome,root.Clone());
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("UnknownOutcome");}
        finally { if(stagingClosure) db.ChangeTracker.Clear(); }
    }
}
