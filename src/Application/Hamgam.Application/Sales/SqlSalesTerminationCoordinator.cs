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

public interface ISalesTerminationAuthorizer { ValueTask<bool> CanTerminateAsync(IEffectiveContext context,CancellationToken ct); }
public sealed record SalesTerminationCommand(string OrderId,string LineId,string ExpectedVersion,string Key,Quantity Quantity,string Reason);
public sealed record SalesTerminationView(string Id,string OrderId,string LineId,string ProductId,string Amount,string Uom,string Reason,string ActorId,DateTimeOffset OccurredAt,string SourceAction,string Version);
public sealed record SalesTerminationResult(string Code,SalesTerminationView? Fact=null,bool Replayed=false);
public sealed record SalesTerminationRecovery(string Code,SalesTerminationView? Fact=null,string? OriginalVersion=null);

public sealed class SqlSalesTerminationCoordinator(SalesOrderPersistenceContext db,SqlSalesDraftStore drafts,ISalesTerminationCoverageReader coverage,SqlCheckpointApprovalPolicy prerequisites,IApprovalMaterialContextReader approvalContexts,IEffectiveContextAccessor? contexts,ISalesTerminationAuthorizer? authorization,TimeProvider clock)
{
    public async Task<SalesTerminationRecovery> RecoverByKeyAsync(string target,string key,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(!await authorization.CanTerminateAsync(context,ct))return new("Unauthorized");
        if(string.IsNullOrWhiteSpace(target) || string.IsNullOrWhiteSpace(key) || key.Length>200)return new("InvalidInput");
        try {
            _=new SalesOrderId(target);var company=InternalIdentityKeyV1.Encode(context.Company.Value);var bytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,key);var hash=SHA256.HashData(bytes);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var row=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Action==5 && x.KeyHash==hash,ct);
            if(row is null)return new("UnknownOutcome");if(!row.KeyBytes.SequenceEqual(bytes))return new("IdempotencyConflict");
            var fact=JsonSerializer.Deserialize<SalesTerminationView>(row.Outcome);using var request=JsonDocument.Parse(row.RequestBytes);
            if(fact is null || fact.ActorId!=context.Actor.Value || fact.OrderId!=target || fact.SourceAction!="SAL-13" || fact.Version!=row.ResultVersion || !request.RootElement.TryGetProperty("ExpectedVersion",out var v) || v.ValueKind!=JsonValueKind.String)return new("UnknownOutcome");
            var version=v.GetString();if(string.IsNullOrWhiteSpace(version))return new("UnknownOutcome");await tx.CommitAsync(ct);return new("Success",fact,version);
        } catch(OperationCanceledException){throw;} catch(ArgumentException){return new("InvalidInput");} catch(Exception){return new("TechnicalFailure");}
    }
    public async Task<SalesTerminationResult> ExecuteAsync(SalesTerminationCommand command,bool recovery=false,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null) return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");
        if(!await authorization.CanTerminateAsync(context,ct))return new("Unauthorized");
        if(command is null || command.Quantity is null || command.Quantity.Amount<=0 || string.IsNullOrWhiteSpace(command.ExpectedVersion) || string.IsNullOrWhiteSpace(command.Key) || command.Key.Length>200 || string.IsNullOrWhiteSpace(command.Reason))return new("InvalidInput");
        var committing=false;
        try {
            var order=new SalesOrderId(command.OrderId);var lineId=new SalesOrderLineId(command.LineId);var owner=InternalIdentityKeyV1.Encode(context.Company.Value);var id=InternalIdentityKeyV1.Encode(order.Value);
            var keyBytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,command.Key);var hash=SHA256.HashData(keyBytes);
            var request=JsonSerializer.SerializeToUtf8Bytes(new { command.OrderId,command.LineId,command.ExpectedVersion,amount=command.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=command.Quantity.Uom.Value,command.Reason });
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);var sql=tx.GetDbTransaction();
            var prior=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Action==5 && x.KeyHash==hash,ct);
            if(prior is not null) {
                if(!prior.KeyBytes.SequenceEqual(keyBytes) || !prior.RequestBytes.SequenceEqual(request))return new("IdempotencyConflict");
                var result=JsonSerializer.Deserialize<SalesTerminationView>(prior.Outcome);
                if(result is null || result.OrderId!=order.Value || result.LineId!=lineId.Value || result.ActorId!=context.Actor.Value || result.Version!=prior.ResultVersion || string.IsNullOrWhiteSpace(result.Version) || result.OccurredAt==default || result.SourceAction!="SAL-13" || result.Reason!=command.Reason || result.Uom!=command.Quantity.Uom.Value || result.Amount!=command.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture))return new("UnknownOutcome");
                return new("Success",result,true);
            }
            if(recovery)return new("UnknownOutcome");
            await using var fulfillment=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer(sql.Connection!).Options);await fulfillment.Database.UseTransactionAsync(sql,ct);
            var plans=new SqlFulfillmentPlanStore(fulfillment);await plans.LockSourceForActionAsync(sql,context.Company,order.Value,ct);
            var header=await db.DraftHeaders.SingleOrDefaultAsync(x=>x.Company==owner && x.Id==id,ct);if(header is null)return new("NotFound");
            if(header.State!=1 || header.Version is not {Length:8})return new("BusinessPrecondition");
            if(Convert.ToBase64String(header.Version)!=command.ExpectedVersion)return new("StaleConflict");
            var material=await drafts.ReadSavedAsync(context.Company,order,ct);var snapshot=material.Order;
            if(snapshot?.Commitment is null)return new("BusinessPrecondition");
            var terminated=await coverage.ReadAsync(sql,snapshot,ct);if(terminated is null)return new("TechnicalFailure");
            if(!await prerequisites.IsEligibleAsync(sql,context.Company,"SAL-13",ct,readMaterial:token=>approvalContexts.ReadAsync(context.Company,"SAL-13",order.Value,token,new(command.LineId,command.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),command.Quantity.Uom.Value,command.Reason))))return new("BusinessPrecondition");
            var line=snapshot.Commitment.Lines.SingleOrDefault(x=>x.Id==lineId);
            if(line is null || line.ProductKind!=CommittedProductKind.Good || line.Quantity.Uom!=command.Quantity.Uom || !terminated.TryGetValue(lineId.Value,out var priorTerminated))return new("BusinessPrecondition");
            var history=await plans.ReadPlanningHistoryAsync(sql,context.Company,order.Value,null,ct);
            if(history.Open.SelectMany(x=>x.Lines).Any(x=>!snapshot.Commitment.Lines.Any(c=>c.Id.Value==x.SalesOrderLineId && c.ProductKind==CommittedProductKind.Good && c.Quantity.Uom==x.Quantity.Uom)) ||
               history.Delivered.SelectMany(x=>x.Lines).Any(x=>!snapshot.Commitment.Lines.Any(c=>c.Id.Value==x.SalesOrderLineId && c.ProductKind==CommittedProductKind.Good && c.Quantity.Uom==x.Quantity.Uom))) throw new InvalidOperationException("Inconsistent fulfillment provenance.");
            var delivered=history.Delivered.SelectMany(x=>x.Lines).Where(x=>x.SalesOrderLineId==lineId.Value).Select(x=>x.Quantity).ToArray();
            var open=history.Open.SelectMany(x=>x.Lines).Where(x=>x.SalesOrderLineId==lineId.Value).Select(x=>x.Quantity).ToArray();
            if(delivered.Concat(open).Any(x=>x.Uom!=line.Quantity.Uom || x.Amount<=0))throw new InvalidOperationException("Invalid source quantities.");
            var available=checked(line.Quantity.Amount-delivered.Sum(x=>x.Amount)-priorTerminated.Amount-open.Sum(x=>x.Amount));
            if(available<0)throw new InvalidOperationException("Contradictory source quantities.");
            if(command.Quantity.Amount>available)return new("BusinessPrecondition");
            var rows=await db.Terminations.AsNoTracking().Where(x=>x.Company==owner && x.OrderId==id).OrderBy(x=>x.Sequence).ToArrayAsync(ct);
            var previous=header.Version.ToArray();db.Entry(header).Property(x=>x.State).IsModified=true;await db.SaveChangesAsync(ct);
            if(header.Version is not {Length:8})throw new InvalidOperationException("Sales version unavailable.");
            var fact=new SalesTerminationRow { Id=InternalIdentityKeyV1.Encode(Guid.NewGuid().ToString("N")),Company=owner,OrderId=id,Sequence=checked(rows.LongLength+1),LineId=InternalIdentityKeyV1.Encode(line.Id.Value),Product=InternalIdentityKeyV1.Encode(line.Product.Value),Uom=InternalIdentityKeyV1.Encode(line.Quantity.Uom.Value),AmountBits=SqlSalesDraftStore.Bytes(command.Quantity.Amount),Actor=InternalIdentityKeyV1.Encode(context.Actor.Value),At=clock.GetUtcNow(),Reason=command.Reason,SourceAction="SAL-13",PreviousVersion=previous,ResultVersion=header.Version.ToArray() };
            db.Terminations.Add(fact);var view=new SalesTerminationView(InternalIdentityKeyV1.Decode(fact.Id),order.Value,lineId.Value,line.Product.Value,command.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),line.Quantity.Uom.Value,command.Reason,context.Actor.Value,fact.At,fact.SourceAction,Convert.ToBase64String(fact.ResultVersion));
            db.MaterialRequests.Add(new() { Company=owner,Action=5,KeyHash=hash,KeyBytes=keyBytes,RequestBytes=request,Outcome=JsonSerializer.SerializeToUtf8Bytes(view),ResultVersion=view.Version,CommittedAt=clock.GetUtcNow() });
            await db.SaveChangesAsync(ct);committing=true;await tx.CommitAsync(ct);return new("Success",view);
        } catch(DbUpdateConcurrencyException) when(!committing) {return new("StaleConflict");}
        catch(OperationCanceledException) when(!committing) {throw;}
        catch(ArgumentException) when(!committing) {return new("InvalidInput");}
        catch(Exception) {return new(committing?"UnknownOutcome":"TechnicalFailure");}
        finally {db.ChangeTracker.Clear();}
    }
}
