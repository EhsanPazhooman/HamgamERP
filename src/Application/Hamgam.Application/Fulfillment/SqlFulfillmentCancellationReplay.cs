using System;
using System.Data;
using System.Data.Common;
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

public sealed class SqlFulfillmentCancellationReplay(FulfillmentDbContext db,SqlFulfillmentPlanStore plans) : IFulfillmentCancellationReplay
{
    private static (byte[] Key,byte[] Request) Encode(ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string reason)=>(JsonSerializer.SerializeToUtf8Bytes(new[] { actor.Value,key }),JsonSerializer.SerializeToUtf8Bytes(new { id=id.Value,version=version.OpaqueValue,reason }));
    private void Enlisted(DbTransaction tx) { if(db.Database.CurrentTransaction?.GetDbTransaction()!=tx || tx.Connection!=db.Database.GetDbConnection() || tx.IsolationLevel!=IsolationLevel.Serializable) throw new InvalidOperationException("The shared serializable Fulfillment transaction is required."); }
    public async Task<CancelFulfillmentResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string reason,CancellationToken ct)
    {
        Enlisted(tx); var canonical=Encode(actor,id,version,key,reason); var owner=InternalIdentityKeyV1.Encode(company.Value); var hash=SHA256.HashData(canonical.Key);
        var row=await db.CancellationRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct); if(row is null) return null;
        if(!row.KeyBytes.SequenceEqual(canonical.Key) || !row.RequestBytes.SequenceEqual(canonical.Request)) return new(CancelFulfillmentCode.IdempotencyConflict);
        if(row.ResultVersion is not {Length:8} || !row.FulfillmentId.SequenceEqual(InternalIdentityKeyV1.Encode(id.Value))) return new(CancelFulfillmentCode.UnknownOutcome);
        var saved=await plans.ReadInTransactionAsync(tx,company,id,ct);
        if(saved.Plan?.Cancellation is null || saved.State!=FulfillmentStoredState.Cancelled || saved.Plan.Cancellation.Actor!=actor || saved.Plan.Cancellation.Reason!=reason || saved.Version!=Convert.ToBase64String(row.ResultVersion)) return new(CancelFulfillmentCode.UnknownOutcome);
        return new(CancelFulfillmentCode.Success,saved.Plan,new(saved.Version),true);
    }
    public Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string reason,PlannedFulfillment outcome,FulfillmentVersion resultVersion,CancellationToken ct)
    {
        Enlisted(tx);ct.ThrowIfCancellationRequested(); if(outcome.Company!=company || outcome.Id!=id || outcome.Cancellation?.Actor!=actor || outcome.Cancellation.Reason!=reason) throw new InvalidOperationException("Cancellation outcome mismatch.");
        var canonical=Encode(actor,id,version,key,reason);var result=Convert.FromBase64String(resultVersion.OpaqueValue);if(result.Length!=8) throw new InvalidOperationException("Invalid result version.");
        db.CancellationRequests.Add(new() { Company=InternalIdentityKeyV1.Encode(company.Value),KeyHash=SHA256.HashData(canonical.Key),KeyBytes=canonical.Key,RequestBytes=canonical.Request,FulfillmentId=InternalIdentityKeyV1.Encode(id.Value),ResultVersion=result });return Task.CompletedTask;
    }
    public async Task<CancelFulfillmentResult> RecoverAsync(IEffectiveContextAccessor? contexts,ICancelFulfillmentAuthorizer? authorizer,FulfillmentId id,FulfillmentVersion version,string key,string reason,CancellationToken ct)
    {
        if(contexts is null || authorizer is null) return new(CancelFulfillmentCode.ContextUnavailable);
        var context=await contexts.GetAsync(ct);if(context?.Company is null || context.Actor is null) return new(CancelFulfillmentCode.ContextUnavailable);
        if(!await authorizer.CanCancelAsync(context,ct)) return new(CancelFulfillmentCode.Unauthorized);
        if(id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(reason)) return new(CancelFulfillmentCode.InvalidInput);
        try { await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); return await BeginAsync(tx.GetDbTransaction(),context.Company,context.Actor,id,version,key,reason,ct) ?? new(CancelFulfillmentCode.UnknownOutcome); }
        catch(OperationCanceledException) { throw; } catch(Exception) { return new(CancelFulfillmentCode.UnknownOutcome); } finally { db.ChangeTracker.Clear(); }
    }
}
