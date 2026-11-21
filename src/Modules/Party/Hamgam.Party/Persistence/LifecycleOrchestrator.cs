using System;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Party.Persistence;

// Unit is Party-owned and represents one transaction; implementations must not
// expose uncommitted changes after disposal. These seams are not Host services.
public interface ILifecycleUnitFactory { Task<ILifecycleUnit> BeginAsync(CancellationToken ct); }
public interface ILifecycleUnit : IAsyncDisposable
{
    Task<LifecycleLockResult> AcquireAsync(byte[] bucket, CancellationToken ct);
    Task<LifecycleOutcomeRow?> FindAsync(byte[] scope, CancellationToken ct);
    Task<LifecycleOutcome> StageAsync(CompanyId company, ActorId actor, LifecycleRequest request, DateTimeOffset at, CancellationToken ct);
    Task StoreAsync(byte[] scope, byte[] canonical, LifecycleOutcome outcome, ActorId actor, DateTimeOffset at, CancellationToken ct);
    Task CommitAsync(CancellationToken ct);
}
public sealed class LifecycleOrchestrator(ILifecycleUnitFactory units, ILifecycleBucketHash hashes)
{
    public async ValueTask<LifecycleOutcome> RecoverAsync(CompanyId company,ActorId actor,string key,LifecycleRequest request,CancellationToken ct)
    {
        var scope=LifecycleIdentityCodec.Scope(company,actor,key,request);var canonical=LifecycleIdentityCodec.Request(request);var bucket=hashes.Hash(scope);
        try { await using var unit=await units.BeginAsync(ct);if(await unit.AcquireAsync(bucket,ct)!=LifecycleLockResult.Acquired) return new(LifecycleOutcomeCode.UnknownOutcome);
            var prior=await unit.FindAsync(scope,ct);return prior is null?new(LifecycleOutcomeCode.UnknownOutcome):Match(prior,scope,canonical); }
        catch(OperationCanceledException) when(ct.IsCancellationRequested) { throw; } catch(Exception) { return new(LifecycleOutcomeCode.UnknownOutcome); }
    }
    public async ValueTask<LifecycleOutcome> ExecuteAsync(CompanyId company, ActorId actor, string key, LifecycleRequest request, TimeProvider clock, CancellationToken ct)
    {
        var scope = LifecycleIdentityCodec.Scope(company, actor, key, request);
        var canonical = LifecycleIdentityCodec.Request(request); var bucket = hashes.Hash(scope); var commitStarted = false;
        try
        {
            await using var unit = await units.BeginAsync(ct);
            var locked = await unit.AcquireAsync(bucket, ct);
            if (locked != LifecycleLockResult.Acquired) return new(locked == LifecycleLockResult.Contended ? LifecycleOutcomeCode.Contention : LifecycleOutcomeCode.TechnicalFailure);
            var prior = await unit.FindAsync(scope, ct);
            if (prior is not null) return Match(prior, scope, canonical);
            var at = clock.GetUtcNow();
            var outcome = await unit.StageAsync(company, actor, request, at, ct);
            if (outcome.Code != LifecycleOutcomeCode.Success) return outcome;
            await unit.StoreAsync(scope, canonical, outcome, actor, at, ct);
            commitStarted = true; await unit.CommitAsync(ct); return outcome;
        }
        catch (DbUpdateConcurrencyException) when (!commitStarted) { return new(LifecycleOutcomeCode.StaleConflict); }
        catch (Exception) when (commitStarted) { return await Recover(scope, canonical, bucket); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { return new(LifecycleOutcomeCode.TechnicalFailure); }
    }
    private async Task<LifecycleOutcome> Recover(byte[] scope, byte[] canonical, byte[] bucket)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await using var unit = await units.BeginAsync(timeout.Token);
            if (await unit.AcquireAsync(bucket, timeout.Token) != LifecycleLockResult.Acquired) return new(LifecycleOutcomeCode.UnknownOutcome);
            var prior = await unit.FindAsync(scope, timeout.Token);
            return prior is null ? new(LifecycleOutcomeCode.UnknownOutcome) : Match(prior, scope, canonical);
        }
        catch (Exception) { return new(LifecycleOutcomeCode.UnknownOutcome); }
    }
    private static LifecycleOutcome Match(LifecycleOutcomeRow prior, byte[] scope, byte[] request)
    {
        if (!prior.Scope.AsSpan().SequenceEqual(scope)) throw new InvalidOperationException("Outcome scope mismatch.");
        return !prior.Request.AsSpan().SequenceEqual(request) ? new(LifecycleOutcomeCode.IdempotencyConflict) : LifecycleOutcomeCodec.Decode(prior.Outcome) with { Replayed = true };
    }
}
