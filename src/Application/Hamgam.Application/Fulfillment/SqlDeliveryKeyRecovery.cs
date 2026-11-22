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

// Read the original actor-scoped replay evidence and delegate fact validation
// to the existing delivery owner. This path performs no business mutation.
public sealed class SqlDeliveryKeyRecovery(FulfillmentDbContext db,SqlDeliveryOwnerCoordinator owner,IEffectiveContextAccessor? contexts,IDeliveryAuthorizer? authorization)
{
    public async Task<DeliveryKeyRecoveryResult> ReadAsync(string target,string key,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null)return new("ContextUnavailable");var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");if(!await authorization.CanDeliverAsync(context,ct))return new("Unauthorized");
        if(string.IsNullOrWhiteSpace(target) || string.IsNullOrWhiteSpace(key) || key.Length>200)return new("InvalidInput");
        try {
            var id=new FulfillmentId(target);var company=InternalIdentityKeyV1.Encode(context.Company.Value);var keyBytes=JsonSerializer.SerializeToUtf8Bytes(new[]{context.Actor.Value,key});var hash=SHA256.HashData(keyBytes);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var row=await db.DeliveryRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.KeyHash==hash,ct);if(row is null)return new("UnknownOutcome");if(!row.KeyBytes.SequenceEqual(keyBytes))return new("IdempotencyConflict");
            using var original=JsonDocument.Parse(row.RequestBytes);var root=original.RootElement;
            if(!root.TryGetProperty("fulfillment",out var reference) || reference.GetString()!=target || !root.TryGetProperty("version",out var version) || string.IsNullOrWhiteSpace(version.GetString()) || !root.TryGetProperty("receiver",out var receiver) || string.IsNullOrWhiteSpace(receiver.GetString()) || !root.TryGetProperty("occurrence",out var at) || !DateTimeOffset.TryParse(at.GetString(),CultureInfo.InvariantCulture,DateTimeStyles.None,out var occurrence))return new("UnknownOutcome");
            var outcome=await owner.BeginAsync(tx.GetDbTransaction(),context.Company,context.Actor,id,new(version.GetString()!),key,receiver.GetString()!,occurrence,ct);
            if(outcome?.Code!=DeliveryCode.Success || !outcome.Replayed || outcome.Delivery is null || outcome.Document is null || outcome.Version is null)return new("UnknownOutcome");
            await tx.CommitAsync(ct);return new("Success",outcome,root.Clone());
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("TechnicalFailure");}
    }
}
