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
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Inventory;
public sealed record DepartureKeyRecoveryResult(string Code,DepartureResult? Outcome=null,JsonElement? OriginalRequest=null);
public sealed class SqlDepartureKeyRecovery(InventoryDbContext db,SqlStockDepartureReplay replay,IEffectiveContextAccessor? contexts,IDepartureAuthorizer? authorization)
{
    public async Task<DepartureKeyRecoveryResult> ReadAsync(string target,string key,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null)return new("ContextUnavailable");var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");if(!await authorization.CanDepartAsync(context,ct))return new("Unauthorized");
        if(string.IsNullOrWhiteSpace(target) || string.IsNullOrWhiteSpace(key) || key.Length>200)return new("InvalidInput");
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company.Value);var keyBytes=JsonSerializer.SerializeToUtf8Bytes(new[]{context.Actor.Value,key});var hash=SHA256.HashData(keyBytes);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var row=await db.DepartureRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.KeyHash==hash,ct);if(row is null)return new("UnknownOutcome");if(!row.KeyBytes.SequenceEqual(keyBytes))return new("IdempotencyConflict");
            using var original=JsonDocument.Parse(row.RequestBytes);var root=original.RootElement;
            string Read(string name)=>root.GetProperty(name).GetString() ?? throw new InvalidOperationException();
            if(Read("fulfillment")!=target || !DateTimeOffset.TryParse(Read("occurrence"),CultureInfo.InvariantCulture,DateTimeStyles.None,out var at))return new("UnknownOutcome");
            Quantity Amount(string amount,string uom)=>new(decimal.Parse(amount,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture),new(uom));
            var mapping=root.GetProperty("mapping").EnumerateArray().Select(x=>new ReservationConsumption(x.GetProperty("id").GetString()!,Amount(x.GetProperty("amount").GetString()!,x.GetProperty("uom").GetString()!))).ToArray();
            var result=await replay.BeginAsync(tx.GetDbTransaction(),context.Company,context.Actor,new(target),new(Read("line")),new(Read("version")),key,Read("warehouse"),Amount(Read("amount"),Read("uom")),at,mapping,ct);
            if(result?.Code!=DepartureCode.Success || !result.Replayed || result.Departure is null || result.Version is null)return new("UnknownOutcome");
            await tx.CommitAsync(ct);return new("Success",result,root.Clone());
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("TechnicalFailure");}
    }
}
