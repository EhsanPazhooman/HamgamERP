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
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Sales;

public sealed record DirectSalesResult(string Code,SalesOrderDraft? Order=null,SalesOrderVersion? Version=null,bool Replayed=false);
public sealed record DirectSalesRecoveryResult(string Code,SalesOrderDraft? Order=null,SalesOrderVersion? Version=null,JsonElement? OriginalRequest=null);
public sealed class SqlDirectSalesCoordinator(SalesOrderPersistenceContext db,SqlSalesDraftStore store,ISalesDraftNumberIssuer issuer,IEffectiveContextAccessor? contexts,IDirectSalesDraftAuthorizer? authorizer,IDirectSalesDraftMaintenanceAuthorizer? maintenanceAuthorizer)
{
    private const int Action=2;
    public async Task<DirectSalesRecoveryResult> RecoverByKeyAsync(string operation,string target,string key,CancellationToken ct=default)
    {
        if(contexts is null || authorizer is null || maintenanceAuthorizer is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Actor is null || context.Company is null)return new("ContextUnavailable");
        if(operation is not ("create" or "maintain"))return new("InvalidInput");
        if(operation=="create" ? !await authorizer.CanCreateAsync(context,ct) : !await maintenanceAuthorizer.CanMaintainDirectAsync(context,ct))return new("Unauthorized");
        if(string.IsNullOrWhiteSpace(target) || string.IsNullOrWhiteSpace(key) || key.Length>200)return new("InvalidInput");
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company.Value);var keyBytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,key);var hash=SHA256.HashData(keyBytes);var action=operation=="create"?Action:3;
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var row=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Action==action && x.KeyHash==hash,ct);
            if(row is null)return new("UnknownOutcome");
            if(!row.KeyBytes.SequenceEqual(keyBytes))return new("IdempotencyConflict");
            var order=SqlSalesMaterialReplayStore.RestoreSnapshot(row.Outcome);
            if(order.Company!=context.Company || order.Source is not null || order.Commitment is not null || string.IsNullOrWhiteSpace(row.ResultVersion))return new("UnknownOutcome");
            using var request=JsonDocument.Parse(row.RequestBytes);
            var field=operation=="create"?"relationship":"id";
            if(!request.RootElement.TryGetProperty(field,out var originalTarget) || originalTarget.GetString()!=target || (operation=="maintain" && order.Id.Value!=target) || (operation=="create" && order.Relationship.Value!=target))return new("UnknownOutcome");
            var result=new DirectSalesRecoveryResult("Success",order,new(row.ResultVersion),request.RootElement.Clone());await tx.CommitAsync(ct);return result;
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("TechnicalFailure");}
    }
    public async Task<DirectSalesResult> MaintainAsync(SalesOrderId id,SalesOrderVersion version,string key,string action,CustomerRelationshipReference? relationship,SalesOrderLineId? lineId,DerivedSalesOrderLine? line,bool recovery=false,CancellationToken ct=default)
    {
        if(contexts is null || maintenanceAuthorizer is null) return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct); if(context?.Actor is null || context.Company is null) return new("ContextUnavailable");
        if(!await maintenanceAuthorizer.CanMaintainDirectAsync(context,ct)) return new("Unauthorized");
        if(id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key) || key.Length>200 || action is not ("put" or "remove" or "relationship") || (action=="relationship" && relationship is null) || (action=="put" && line is null) || (action=="remove" && lineId is null)) return new("InvalidInput");
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company.Value); var keyBytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,key); var hash=SHA256.HashData(keyBytes);
            var payload=JsonSerializer.SerializeToUtf8Bytes(new { id=id.Value,version=version.OpaqueValue,action,relationship=relationship?.Value,lineId=lineId?.Value,line=line is null?null:new { id=line.Id.Value,product=line.Product.Value,amount=line.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=line.Quantity.Uom.Value,price=line.Price?.Amount.ToString("G29",CultureInfo.InvariantCulture),currency=line.Price?.Currency.Value } });
            var missingPrice=false;
            var result=await store.MaintainAsync(context.Company,id,version.OpaqueValue,order=>null,ct,
                async (tx,token)=> { var prior=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Action==3 && x.KeyHash==hash,token);
                    if(prior is null) return recovery?new SqlSalesDraftResult(SqlSalesDraftStatus.UnknownOutcome):null;
                    if(!prior.KeyBytes.SequenceEqual(keyBytes) || !prior.RequestBytes.SequenceEqual(payload)) return new(SqlSalesDraftStatus.IdempotencyConflict);
                    var restored=SqlSalesMaterialReplayStore.RestoreSnapshot(prior.Outcome);
                    if(restored.Company!=context.Company || restored.Id!=id || restored.Source is not null || restored.Commitment is not null || string.IsNullOrWhiteSpace(prior.ResultVersion)) return new(SqlSalesDraftStatus.UnknownOutcome);
                    return new(SqlSalesDraftStatus.Success,restored,prior.ResultVersion,true); },
                (tx,outcome,token)=> { if(outcome.Order is null || outcome.Version is null) throw new InvalidOperationException("Missing direct draft outcome.");
                    db.MaterialRequests.Add(new() { Company=company,Action=3,KeyHash=hash,KeyBytes=keyBytes,RequestBytes=payload,Outcome=SqlSalesMaterialReplayStore.CaptureSnapshot(outcome.Order),ResultVersion=outcome.Version,CommittedAt=DateTimeOffset.UtcNow }); return Task.CompletedTask; },
                async (tx,order,token)=> {
                    if(action=="remove") return order.RemoveDirectLine(lineId!);
                    if(action=="relationship") return order.ChangeRelationship(relationship!);
                    if(line!.Price is not null) throw new ArgumentException("Manual price override is retired.");
                    var existing=order.Lines.SingleOrDefault(x=>x.Id==line.Id && x.Product==line.Product);
                    var price=existing is null ? await store.ReadSalesPriceAsync(tx,context.Company,line.Product,token) : existing.Price;
                    if(price is null) { missingPrice=true; return null; }
                    return order.PutDirectLine(line.Id,line.Product,line.Quantity,price);
                });
            return result.Status switch { SqlSalesDraftStatus.Success when result.Order is not null && result.Version is not null=>new("Success",result.Order,new(result.Version),result.Replayed),SqlSalesDraftStatus.NotFound=>new("NotFound"),SqlSalesDraftStatus.Stale=>new("StaleConflict"),SqlSalesDraftStatus.Rejected=>new(missingPrice?"MissingProductPrice":"BusinessPrecondition"),SqlSalesDraftStatus.InvalidReference=>new("InvalidInput"),SqlSalesDraftStatus.IdempotencyConflict=>new("IdempotencyConflict"),SqlSalesDraftStatus.UnknownOutcome=>new("UnknownOutcome"),_=>new("TechnicalFailure") };
        } catch(OperationCanceledException) { throw; } catch(ArgumentException) { return new("InvalidInput"); } catch(Exception) { return new("TechnicalFailure"); }
    }
    public async Task<DirectSalesResult> CreateAsync(CustomerRelationshipReference relationship,DerivedSalesOrderLine[] lines,string key,bool recovery=false,CancellationToken ct=default)
    {
        if(contexts is null || authorizer is null) return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct); if(context?.Actor is null || context.Company is null) return new("ContextUnavailable");
        if(!await authorizer.CanCreateAsync(context,ct)) return new("Unauthorized");
        if(relationship is null || lines is null || string.IsNullOrWhiteSpace(key) || key.Length>200 || lines.Any(x=>x is null || x.SourceLineId is not null || x.Quantity.Amount<=0) || lines.Select(x=>x.Id).Distinct().Count()!=lines.Length) return new("InvalidInput");
        var committing=false;
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company.Value); var keyBytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,key); var hash=SHA256.HashData(keyBytes);
            var request=JsonSerializer.SerializeToUtf8Bytes(new { relationship=relationship.Value,lines=lines.Select(x=>new { id=x.Id.Value,product=x.Product.Value,amount=x.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value,price=x.Price?.Amount.ToString("G29",CultureInfo.InvariantCulture),currency=x.Price?.Currency.Value }).ToArray() });
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); var sql=tx.GetDbTransaction();
            var previous=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Action==Action && x.KeyHash==hash,ct);
            if(previous is not null) {
                if(!previous.KeyBytes.SequenceEqual(keyBytes) || !previous.RequestBytes.SequenceEqual(request)) return new("IdempotencyConflict");
                var replay=SqlSalesMaterialReplayStore.RestoreSnapshot(previous.Outcome);
                if(replay.Company!=context.Company || replay.Source is not null || replay.Commitment is not null || string.IsNullOrWhiteSpace(previous.ResultVersion)) return new("UnknownOutcome");
                return new("Success",replay,new(previous.ResultVersion),true);
            }
            if(recovery) return new("UnknownOutcome");
            var id=new SalesOrderId(Guid.NewGuid().ToString("N")); var provisional=SalesOrderDraft.CreateDirect(id,context.Company,new("validation"),relationship);
            foreach(var line in lines)
            {
                if(line.Price is not null) return new("InvalidInput");
                var price=await store.ReadSalesPriceAsync(sql,context.Company,line.Product,ct);
                if(price is null) return new("MissingProductPrice");
                provisional=provisional.PutDirectLine(line.Id,line.Product,line.Quantity,price);
            }
            if(!await store.ValidateReferencesAsync(sql,provisional,ct)) return new("BusinessPrecondition");
            var number=await issuer.ReserveAsync(sql,context.Company,ct); if(number.EqualityKeyHash is not {Length:32}) throw new InvalidOperationException("Invalid number allocation.");
            var order=SalesOrderDraft.Restore(id,context.Company,number.Number,null,relationship,provisional.Lines); var idBytes=InternalIdentityKeyV1.Encode(id.Value);
            db.DraftHeaders.Add(new() { Id=idBytes,Company=company,Number=number.Number.Value,NumberKeyHash=number.EqualityKeyHash,SourceKind=0,Relationship=InternalIdentityKeyV1.Encode(relationship.Value),State=0 });
            db.DraftLines.AddRange(order.Lines.Select((line,position)=>SqlSalesDraftStore.Row(idBytes,line,position)));
            await db.SaveChangesAsync(ct); var saved=await store.ReadSavedAsync(context.Company,id,ct);
            if(saved.Order is null || saved.Order.Source is not null || saved.Version is null || !SalesOrderFacts.Equal(order,saved.Order)) throw new InvalidOperationException("Direct order readback mismatch.");
            db.MaterialRequests.Add(new() { Company=company,Action=Action,KeyHash=hash,KeyBytes=keyBytes,RequestBytes=request,Outcome=SqlSalesMaterialReplayStore.CaptureSnapshot(saved.Order),ResultVersion=saved.Version,CommittedAt=DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(ct); committing=true; await tx.CommitAsync(ct); return new("Success",saved.Order,new(saved.Version));
        } catch(OperationCanceledException) when(!committing) { throw; }
        catch(ArgumentException) when(!committing) { return new("InvalidInput"); }
        catch(Exception) { return new(committing?"UnknownOutcome":"TechnicalFailure"); }
        finally { db.ChangeTracker.Clear(); }
    }
}
