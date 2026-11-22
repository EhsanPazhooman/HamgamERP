using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Application.Workflow;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Sales;

public interface ISalesFinalizationAuthorizer { ValueTask<bool> CanCancelAsync(IEffectiveContext context,CancellationToken ct); ValueTask<bool> CanCloseAsync(IEffectiveContext context,CancellationToken ct); }
public sealed record SalesFinalizationCommand(string OrderId,string ExpectedVersion,string Key,string Action,string? Reason);
public sealed record SalesFinalizationView(string OrderId,string State,string ActorId,DateTimeOffset OccurredAt,string? Reason,string Version);
public sealed record SalesFinalizationResult(string Code,SalesFinalizationView? Fact=null,bool Replayed=false);
public sealed record SalesFinalizationRecovery(string Code,SalesFinalizationView? Fact=null,string? OriginalVersion=null);
public sealed class SqlSalesFinalizationCoordinator(SalesOrderPersistenceContext db,SqlSalesDraftStore drafts,ISalesTerminationCoverageReader coverage,SqlCheckpointApprovalPolicy prerequisites,IApprovalMaterialContextReader approvalContexts,IEffectiveContextAccessor? contexts,ISalesFinalizationAuthorizer? authorization,TimeProvider clock)
{
    public async Task<SalesFinalizationRecovery> RecoverByKeyAsync(string target,string key,string action,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null)return new("ContextUnavailable");var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(action is not ("cancel" or "close") || string.IsNullOrWhiteSpace(target) || string.IsNullOrWhiteSpace(key) || key.Length>200)return new("InvalidInput");
        if(!(action=="cancel"?await authorization.CanCancelAsync(context,ct):await authorization.CanCloseAsync(context,ct)))return new("Unauthorized");
        try {
            _=new SalesOrderId(target);var company=InternalIdentityKeyV1.Encode(context.Company.Value);var bytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,key);var hash=SHA256.HashData(bytes);var code=action=="cancel"?6:7;
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var row=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Action==code && x.KeyHash==hash,ct);
            if(row is null)return new("UnknownOutcome");if(!row.KeyBytes.SequenceEqual(bytes))return new("IdempotencyConflict");
            var fact=JsonSerializer.Deserialize<SalesFinalizationView>(row.Outcome);using var request=JsonDocument.Parse(row.RequestBytes);
            if(fact is null || fact.ActorId!=context.Actor.Value || fact.OrderId!=target || fact.State!=(action=="cancel"?"Cancelled":"Closed") || fact.Version!=row.ResultVersion || !request.RootElement.TryGetProperty("ExpectedVersion",out var v) || v.ValueKind!=JsonValueKind.String)return new("UnknownOutcome");
            var version=v.GetString();if(string.IsNullOrWhiteSpace(version))return new("UnknownOutcome");await tx.CommitAsync(ct);return new("Success",fact,version);
        } catch(OperationCanceledException){throw;} catch(ArgumentException){return new("InvalidInput");} catch(Exception){return new("TechnicalFailure");}
    }
    public async Task<SalesFinalizationResult> ExecuteAsync(SalesFinalizationCommand command,bool recovery=false,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null)return new("ContextUnavailable");var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(command is null || command.Action is not ("cancel" or "close") || string.IsNullOrWhiteSpace(command.ExpectedVersion) || string.IsNullOrWhiteSpace(command.Key) || command.Key.Length>200 || (command.Action=="cancel" && string.IsNullOrWhiteSpace(command.Reason)))return new("InvalidInput");
        if(!(command.Action=="cancel"?await authorization.CanCancelAsync(context,ct):await authorization.CanCloseAsync(context,ct)))return new("Unauthorized");
        var committing=false;
        try {
            var orderId=new SalesOrderId(command.OrderId);var owner=InternalIdentityKeyV1.Encode(context.Company.Value);var id=InternalIdentityKeyV1.Encode(orderId.Value);var action=command.Action=="cancel"?6:7;
            var keyBytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,command.Key);var hash=SHA256.HashData(keyBytes);var request=JsonSerializer.SerializeToUtf8Bytes(new { command.OrderId,command.ExpectedVersion,command.Action,command.Reason });
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var sql=tx.GetDbTransaction();
            var prior=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Action==action && x.KeyHash==hash,ct);
            if(prior is not null) {if(!prior.KeyBytes.SequenceEqual(keyBytes) || !prior.RequestBytes.SequenceEqual(request))return new("IdempotencyConflict");var fact=JsonSerializer.Deserialize<SalesFinalizationView>(prior.Outcome);if(fact is null || fact.OrderId!=orderId.Value || fact.ActorId!=context.Actor.Value || fact.Version!=prior.ResultVersion || string.IsNullOrWhiteSpace(fact.Version) || fact.OccurredAt==default || fact.State!=(command.Action=="cancel"?"Cancelled":"Closed") || fact.Reason!=command.Reason)return new("UnknownOutcome");return new("Success",fact,true);}
            if(recovery)return new("UnknownOutcome");
            await using var fulfillment=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer(sql.Connection!).Options);await fulfillment.Database.UseTransactionAsync(sql,ct);var plans=new SqlFulfillmentPlanStore(fulfillment);await plans.LockSourceForActionAsync(sql,context.Company,orderId.Value,ct);
            var header=await db.DraftHeaders.SingleOrDefaultAsync(x=>x.Company==owner && x.Id==id,ct);if(header is null)return new("NotFound");if(header.State!=1 || header.Version is not {Length:8})return new("BusinessPrecondition");if(Convert.ToBase64String(header.Version)!=command.ExpectedVersion)return new("StaleConflict");
            var snapshot=(await drafts.ReadSavedAsync(context.Company,orderId,ct)).Order;if(snapshot?.Commitment is null || snapshot.Finalization is not null)return new("BusinessPrecondition");
            var terminated=await coverage.ReadAsync(sql,snapshot,ct);if(terminated is null)return new("TechnicalFailure");
            if(!await prerequisites.IsEligibleAsync(sql,context.Company,command.Action=="cancel"?"SAL-14":"SAL-15",ct,readMaterial:token=>approvalContexts.ReadAsync(context.Company,command.Action=="cancel"?"SAL-14":"SAL-15",orderId.Value,token,new(null,null,null,command.Reason))))return new("BusinessPrecondition");
            var history=await plans.ReadPlanningHistoryAsync(sql,context.Company,orderId.Value,null,ct);if(history.Open.Count!=0 || (command.Action=="cancel" && history.Delivered.Count!=0))return new("BusinessPrecondition");
            var goods=snapshot.Commitment.Lines.Where(x=>x.ProductKind==CommittedProductKind.Good).ToArray();if(goods.Length!=snapshot.Commitment.Lines.Count || goods.Length!=terminated.Count)return new("TechnicalFailure");
            var quantities=goods.Select(line=> {var delivered=history.Delivered.SelectMany(x=>x.Lines).Where(x=>x.SalesOrderLineId==line.Id.Value).Select(x=>x.Quantity).ToArray();if(!terminated.TryGetValue(line.Id.Value,out var term) || term.Uom!=line.Quantity.Uom || delivered.Any(x=>x.Uom!=line.Quantity.Uom || x.Amount<=0))throw new InvalidOperationException("Inconsistent quantities.");var remaining=checked(line.Quantity.Amount-delivered.Sum(x=>x.Amount)-term.Amount);if(remaining<0)throw new InvalidOperationException("Negative remaining quantity.");return (Line:line,Remaining:remaining);}).ToArray();
            if(history.Delivered.SelectMany(x=>x.Lines).Any(x=>!goods.Any(g=>g.Id.Value==x.SalesOrderLineId)))throw new InvalidOperationException("Invalid delivery provenance.");
            if(command.Action=="close" && quantities.Any(x=>x.Remaining!=0))return new("BusinessPrecondition");
            var rows=await db.Terminations.AsNoTracking().Where(x=>x.Company==owner && x.OrderId==id).OrderBy(x=>x.Sequence).ToArrayAsync(ct);var sequence=rows.LongLength;
            if(command.Action=="cancel") foreach(var quantity in quantities.Where(x=>x.Remaining>0)) {
                var previous=header.Version.ToArray();db.Entry(header).Property(x=>x.State).IsModified=true;await db.SaveChangesAsync(ct);
                db.Terminations.Add(new() {Id=InternalIdentityKeyV1.Encode(Guid.NewGuid().ToString("N")),Company=owner,OrderId=id,Sequence=checked(++sequence),LineId=InternalIdentityKeyV1.Encode(quantity.Line.Id.Value),Product=InternalIdentityKeyV1.Encode(quantity.Line.Product.Value),Uom=InternalIdentityKeyV1.Encode(quantity.Line.Quantity.Uom.Value),AmountBits=SqlSalesDraftStore.Bytes(quantity.Remaining),Actor=InternalIdentityKeyV1.Encode(context.Actor.Value),At=clock.GetUtcNow(),Reason=command.Reason!,SourceAction="SAL-14",PreviousVersion=previous,ResultVersion=header.Version.ToArray() });await db.SaveChangesAsync(ct);
            }
            var beforeFinal=header.Version.ToArray();header.State=command.Action=="cancel"?2:3;await db.SaveChangesAsync(ct);if(header.Version is not {Length:8})throw new InvalidOperationException("Sales version unavailable.");
            var at=clock.GetUtcNow();db.Finalizations.Add(new() {OrderId=id,Company=owner,State=header.State,Actor=InternalIdentityKeyV1.Encode(context.Actor.Value),At=at,Reason=command.Reason,PreviousVersion=beforeFinal,ResultVersion=header.Version.ToArray()});await db.SaveChangesAsync(ct);
            var saved=(await drafts.ReadSavedAsync(context.Company,orderId,ct)).Order;if(saved?.Finalization is null || await coverage.ReadAsync(sql,saved,ct) is null)throw new InvalidOperationException("Finalization readback failed.");
            var view=new SalesFinalizationView(orderId.Value,saved.Finalization.State.ToString(),context.Actor.Value,at,command.Reason,Convert.ToBase64String(header.Version));db.MaterialRequests.Add(new() {Company=owner,Action=action,KeyHash=hash,KeyBytes=keyBytes,RequestBytes=request,Outcome=JsonSerializer.SerializeToUtf8Bytes(view),ResultVersion=view.Version,CommittedAt=clock.GetUtcNow()});await db.SaveChangesAsync(ct);
            committing=true;await tx.CommitAsync(ct);return new("Success",view);
        } catch(DbUpdateConcurrencyException) when(!committing) {return new("StaleConflict");}catch(OperationCanceledException) when(!committing) {throw;}catch(ArgumentException) when(!committing) {return new("InvalidInput");}catch(Exception) {return new(committing?"UnknownOutcome":"TechnicalFailure");}finally {db.ChangeTracker.Clear();}
    }
}
