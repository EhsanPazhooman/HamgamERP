using System;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Sales;

public interface ICustomerOrderRejectionAuthorizer { ValueTask<bool> CanRejectAsync(IEffectiveContext context,CancellationToken ct); }
public sealed record CustomerOrderRejectionResult(string Code,CustomerOrder? Order=null,CustomerOrderVersion? Version=null,bool Replayed=false);
// Rejection has no relationship eligibility or non-empty-line prerequisite.
public sealed class SqlCustomerOrderRejection(SalesOrderPersistenceContext db,IEffectiveContextAccessor? contexts,ICustomerOrderRejectionAuthorizer? authorization,TimeProvider clock)
{
    public async Task<CustomerOrderRejectionResult> ExecuteAsync(CustomerOrderId id,CustomerOrderVersion version,string key,string? reason,bool recovery=false,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null) return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct); if(context?.Actor is null || context.Company is null) return new("ContextUnavailable");
        if(!await authorization.CanRejectAsync(context,ct)) return new("Unauthorized");
        if(id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key) || key.Length>200) return new("InvalidInput");
        var committing=false;
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company.Value); var orderId=InternalIdentityKeyV1.Encode(id.Value);
            var keyBytes=SqlSalesMaterialReplayStore.Encode(context.Actor.Value,key); var hash=SHA256.HashData(keyBytes);
            var payload=JsonSerializer.SerializeToUtf8Bytes(new { id=id.Value,version=version.OpaqueValue,reason });
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var prior=await db.MaterialRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Action==4 && x.KeyHash==hash,ct);
            if(prior is not null && (!prior.KeyBytes.SequenceEqual(keyBytes) || !prior.RequestBytes.SequenceEqual(payload))) return new("IdempotencyConflict");
            if(prior is null && recovery) return new("UnknownOutcome");
            var header=await db.Headers.SingleOrDefaultAsync(x=>x.Company==company && x.Id==orderId,ct); if(header is null) return new(prior is null?"NotFound":"UnknownOutcome");
            var lines=await db.Lines.Where(x=>x.OrderId==orderId).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var facts=await db.Facts.AsNoTracking().Where(x=>x.OrderId==orderId).ToArrayAsync(ct);
            var current=CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(header,lines,facts));
            if(prior is not null) {
                if(current.Order.State!=CustomerOrderState.Rejected || current.Order.Rejection?.Actor!=context.Actor || current.Order.Rejection.Reason!=reason || prior.ResultVersion!=current.Version.OpaqueValue) return new("UnknownOutcome");
                return new("Success",current.Order,new(prior.ResultVersion),true);
            }
            if(current.Version.OpaqueValue!=version.OpaqueValue) return new("StaleConflict");
            if(current.Order.State!=CustomerOrderState.Open) return new("BusinessPrecondition");
            var rejected=current.Order.Reject(context.Actor,clock.GetUtcNow(),reason);
            CustomerOrderWritePreparation.Stage(db,header,lines,facts,context.Company,id,version,rejected); await db.SaveChangesAsync(ct);
            var savedHeader=await db.Headers.AsNoTracking().SingleAsync(x=>x.Company==company && x.Id==orderId,ct);
            var savedLines=await db.Lines.AsNoTracking().Where(x=>x.OrderId==orderId).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var savedFacts=await db.Facts.AsNoTracking().Where(x=>x.OrderId==orderId).ToArrayAsync(ct);
            var saved=CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(savedHeader,savedLines,savedFacts));
            if(saved.Order.Rejection!=rejected.Rejection || saved.Order.State!=CustomerOrderState.Rejected || !saved.Order.Lines.SequenceEqual(rejected.Lines)) throw new InvalidOperationException("Rejection readback mismatch.");
            db.MaterialRequests.Add(new() { Company=company,Action=4,KeyHash=hash,KeyBytes=keyBytes,RequestBytes=payload,Outcome=orderId,ResultVersion=saved.Version.OpaqueValue,CommittedAt=clock.GetUtcNow() });
            await db.SaveChangesAsync(ct); committing=true; await tx.CommitAsync(ct); return new("Success",saved.Order,saved.Version);
        } catch(DbUpdateConcurrencyException) when(!committing) { return new("StaleConflict"); }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception) { return new(committing?"UnknownOutcome":"TechnicalFailure"); }
        finally { db.ChangeTracker.Clear(); }
    }
}
