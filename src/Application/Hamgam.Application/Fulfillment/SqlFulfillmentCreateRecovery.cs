using System;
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

namespace Hamgam.Application.Fulfillment;

public sealed record FulfillmentCreateRecoveryResult(string Code,PlannedFulfillment? Plan=null,string? Version=null,JsonElement? OriginalRequest=null);
// The existing owner key encodes the trusted actor. The original request and
// outcome are read only after the Company, key and source have been checked.
public sealed class SqlFulfillmentCreateRecovery(FulfillmentDbContext db,SqlFulfillmentPlanStore plans,IEffectiveContextAccessor? contexts,IPlanFulfillmentAuthorizer? authorization)
{
    public async Task<FulfillmentCreateRecoveryResult> ReadAsync(string source,string key,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null)return new("ContextUnavailable");var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");if(!await authorization.CanPlanAsync(context,ct))return new("Unauthorized");
        if(string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(key) || key.Length>200)return new("InvalidInput");
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company.Value);var keyBytes=JsonSerializer.SerializeToUtf8Bytes(new[]{context.Actor.Value,key});var hash=SHA256.HashData(keyBytes);
            var row=await db.CreateRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.KeyHash==hash,ct);
            if(row is null)return new("UnknownOutcome");if(!row.KeyBytes.SequenceEqual(keyBytes))return new("CorrelationConflict");
            using var original=JsonDocument.Parse(row.RequestBytes);if(!original.RootElement.TryGetProperty("source",out var target) || target.GetString()!=source)return new("UnknownOutcome");
            var result=await plans.RecoverCreateAsync(context.Company,new(keyBytes,row.RequestBytes),ct);
            if(result.Status!=SqlPlanStatus.Success || !result.Replayed || result.Plan is null || result.Plan.Company!=context.Company || result.Plan.SalesOrderId!=source || string.IsNullOrWhiteSpace(result.Version))return new("UnknownOutcome");
            return new("Success",result.Plan,result.Version,original.RootElement.Clone());
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("TechnicalFailure");}
    }
}
