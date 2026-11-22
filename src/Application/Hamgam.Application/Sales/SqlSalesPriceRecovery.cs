using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Sales;

// Uses the Sales material replay table and the same serializable transaction
// as the Draft mutation. No legacy rows are attributed to the current actor.
public sealed class SqlSalesPriceRecovery(SalesOrderPersistenceContext db,SqlSalesDraftStore store,IEffectiveContextAccessor? contexts,ISalesDraftAuthorizer? authorizer,TimeProvider clock)
{
    private const int Action=8;
    public sealed record Result(string Code,SalesOrderDraft? Order=null,string? Version=null,JsonElement? OriginalRequest=null,bool Replayed=false,string? ActorId=null);
    public async Task<Result> ExecuteAsync(SalesOrderId? id,SalesOrderVersion? version,SalesOrderLineId? line,MonetaryAmount? price,string? key,CancellationToken ct=default)
    {
        try {
            var context=contexts is null?null:await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
            if(authorizer is null || !await authorizer.CanMaintainAsync(context,ct))return new("Unauthorized");
            if(id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || line is null || string.IsNullOrWhiteSpace(key) || key.Length>200)return new("InvalidInput");
            var owner=InternalIdentityKeyV1.Encode(context.Company.Value);var actor=InternalIdentityKeyV1.Encode(context.Actor.Value);var keyBytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,key);var hash=SHA256.HashData(keyBytes);
            var request=JsonSerializer.SerializeToUtf8Bytes(new {schema=1,id=id.Value,version=version.OpaqueValue,line=line.Value,amount=price?.Amount.ToString("G29",CultureInfo.InvariantCulture),currency=price?.Currency.Value});
            var result=await store.MaintainAsync(context.Company,id,version.OpaqueValue,order=>order.SetPrice(line,price),ct,
                async (tx,token)=>{var row=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Action==Action && x.KeyHash==hash,token);
                    if(row is null)return null;if(!row.KeyBytes.SequenceEqual(keyBytes) || !row.RequestBytes.SequenceEqual(request))return new(SqlSalesDraftStatus.IdempotencyConflict);
                    if(row.Actor is null || !row.Actor.SequenceEqual(actor))return new(SqlSalesDraftStatus.UnknownOutcome);
                    var saved=SqlSalesMaterialReplayStore.RestoreSnapshot(row.Outcome);if(saved.Company!=context.Company || saved.Id!=id || saved.Commitment is not null || string.IsNullOrWhiteSpace(row.ResultVersion))return new(SqlSalesDraftStatus.UnknownOutcome);
                    return new(SqlSalesDraftStatus.Success,saved,row.ResultVersion,true);},
                (tx,outcome,token)=>{if(outcome.Order is null || outcome.Version is null)throw new InvalidOperationException("Missing price outcome.");db.MaterialRequests.Add(new() {Company=owner,Action=Action,KeyHash=hash,KeyBytes=keyBytes,Actor=actor,RequestBytes=request,Outcome=SqlSalesMaterialReplayStore.CaptureSnapshot(outcome.Order),ResultVersion=outcome.Version,CommittedAt=clock.GetUtcNow()});return Task.CompletedTask;});
            var code=result.Status switch {SqlSalesDraftStatus.Success=>"Success",SqlSalesDraftStatus.NotFound=>"NotFound",SqlSalesDraftStatus.Stale=>"StaleConflict",SqlSalesDraftStatus.Rejected=>"BusinessPrecondition",SqlSalesDraftStatus.InvalidReference=>"InvalidInput",SqlSalesDraftStatus.IdempotencyConflict=>"IdempotencyConflict",SqlSalesDraftStatus.UnknownOutcome=>"UnknownOutcome",_=>"TechnicalFailure"};
            using var original=JsonDocument.Parse(request);return new(code,result.Order,result.Version,original.RootElement.Clone(),result.Replayed,context.Actor.Value);
        } catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("UnknownOutcome");}
    }
    public async Task<Result> RecoverAsync(SalesOrderId? id,string? key,CancellationToken ct=default)
    {
        try {var context=contexts is null?null:await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
            if(authorizer is null || !await authorizer.CanMaintainAsync(context,ct))return new("Unauthorized");if(id is null || string.IsNullOrWhiteSpace(key) || key.Length>200)return new("InvalidInput");
            var owner=InternalIdentityKeyV1.Encode(context.Company.Value);var actor=InternalIdentityKeyV1.Encode(context.Actor.Value);var keyBytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,key);var hash=SHA256.HashData(keyBytes);
            var row=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Action==Action && x.KeyHash==hash,ct);if(row is null)return new("UnknownOutcome");
            if(!row.KeyBytes.SequenceEqual(keyBytes) || row.Actor is null || !row.Actor.SequenceEqual(actor))return new("UnknownOutcome");
            using var request=JsonDocument.Parse(row.RequestBytes);var root=request.RootElement;var saved=SqlSalesMaterialReplayStore.RestoreSnapshot(row.Outcome);
            if(!root.TryGetProperty("schema",out var schema) || schema.GetInt32()!=1 || root.GetProperty("id").GetString()!=id.Value || saved.Id!=id || saved.Company!=context.Company || saved.Commitment is not null || string.IsNullOrWhiteSpace(row.ResultVersion))return new("UnknownOutcome");
            var line=root.GetProperty("line").GetString();var amount=root.GetProperty("amount");var currency=root.GetProperty("currency");var savedLine=saved.Lines.SingleOrDefault(x=>x.Id.Value==line);
            if(savedLine is null || (amount.ValueKind==JsonValueKind.Null ? savedLine.Price is not null || currency.ValueKind!=JsonValueKind.Null : currency.ValueKind!=JsonValueKind.String || savedLine.Price is null || !decimal.TryParse(amount.GetString(),NumberStyles.Float,CultureInfo.InvariantCulture,out var parsed) || savedLine.Price.Amount!=parsed || savedLine.Price.Currency.Value!=currency.GetString()))return new("UnknownOutcome");
            return new("Success",saved,row.ResultVersion,root.Clone(),true,context.Actor.Value);
        } catch(OperationCanceledException){throw;}catch(Exception){return new("UnknownOutcome");}
    }
}
