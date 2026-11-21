using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Party.Persistence;

// Non-production candidate; no Host registration. Authorization is performed by application.
public sealed class EfPartyLifecycleTransaction(IDbContextFactory<PartyDbContext> contexts, ILifecycleBucketLock locks, ILifecycleBucketHash hashes) : IPartyLifecycleTransaction
{
    private static RelationshipVersion Version(byte[] bytes) => new(Convert.ToBase64String(bytes));
    public async ValueTask<VersionedRelationship?> ReadAsync(CompanyId company, CustomerRelationshipId id, CancellationToken cancellationToken)
    {
        await using var db = await contexts.CreateDbContextAsync(cancellationToken);
        await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,cancellationToken);
        var store = new EfCustomerRelationshipStore(db);
        var rows = await store.WithHistory(store.ById(company, id)).ToListAsync(cancellationToken); var row = rows.FirstOrDefault();
        var result=row is null ? null : new VersionedRelationship(EfCustomerRelationshipStore.MapRows(rows).Single(), Version(row.Relationship.Version)); await transaction.CommitAsync(cancellationToken);return result;
    }
    public ValueTask<LifecycleOutcome> ExecuteAsync(CompanyId company, ActorId actor, string key, LifecycleRequest request, TimeProvider clock, CancellationToken cancellationToken) =>
        new LifecycleOrchestrator(new EfLifecycleUnitFactory(contexts, locks), hashes).ExecuteAsync(company, actor, key, request, clock, cancellationToken);
    public ValueTask<LifecycleOutcome> RecoverAsync(CompanyId company,ActorId actor,string key,LifecycleRequest request,CancellationToken cancellationToken)=>new LifecycleOrchestrator(new EfLifecycleUnitFactory(contexts,locks),hashes).RecoverAsync(company,actor,key,request,cancellationToken);

    private sealed class EfLifecycleUnitFactory(IDbContextFactory<PartyDbContext> contexts, ILifecycleBucketLock locks) : ILifecycleUnitFactory
    {
        public async Task<ILifecycleUnit> BeginAsync(CancellationToken ct)
        {
            var db = await contexts.CreateDbContextAsync(ct);
            try { return new Unit(db, await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct), locks); }
            catch { await db.DisposeAsync(); throw; }
        }
    }
    private sealed class Unit(PartyDbContext db, IDbContextTransaction tx, ILifecycleBucketLock locks) : ILifecycleUnit
    {
        public Task<LifecycleLockResult> AcquireAsync(byte[] bucket, CancellationToken ct) => locks.AcquireAsync(db, bucket, ct);
        public async Task<LifecycleOutcomeRow?> FindAsync(byte[] scope, CancellationToken ct)
        {
            var candidates = await db.Set<LifecycleOutcomeRow>().AsNoTracking().Where(x => x.Scope == scope).ToListAsync(ct);
            return candidates.Where(x => x.Scope.AsSpan().SequenceEqual(scope)).SingleOrDefault();
        }
        public async Task<LifecycleOutcome> StageAsync(CompanyId company, ActorId actor, LifecycleRequest request, DateTimeOffset at, CancellationToken ct)
        {
            var primitive = new EfLifecyclePrimitive(db); var row = await primitive.LoadAsync(company, request.Id, ct);
            if (row is null) return new(LifecycleOutcomeCode.NotFound);
            byte[] expected; try { expected = Convert.FromBase64String(request.ExpectedVersion.OpaqueValue); } catch (FormatException) { return new(LifecycleOutcomeCode.StaleConflict); }
            if (!EfLifecyclePrimitive.MatchesVersion(row, expected)) return new(LifecycleOutcomeCode.StaleConflict);
            if (row.State == request.Target) return new(LifecycleOutcomeCode.BusinessPrecondition);
            var before = await new EfCustomerRelationshipStore(db).FindByIdAsync(company, request.Id, ct);
            if (before is null) return new(LifecycleOutcomeCode.NotFound);
            if (primitive.Prepare(row, expected, request.Target, actor, at) != LifecyclePreparationResult.Prepared) return new(LifecycleOutcomeCode.BusinessPrecondition);
            await db.SaveChangesAsync(ct); // obtains rowversion, still inside the transaction
            var facts = before.History.Append(new LifecycleChange(request.Target, actor, at)).ToArray();
            var result = CustomerRelationship.Restore(before.Id, before.Party, before.Company, request.Target, facts);
            return new(LifecycleOutcomeCode.Success, new(result, Version(row.Version)));
        }
        public async Task StoreAsync(byte[] scope, byte[] canonical, LifecycleOutcome outcome, ActorId actor, DateTimeOffset at, CancellationToken ct)
        { db.Add(new LifecycleOutcomeRow(scope, canonical, LifecycleOutcomeCodec.Encode(outcome), actor.Value, at)); await db.SaveChangesAsync(ct); }
        public Task CommitAsync(CancellationToken ct) => tx.CommitAsync(ct);
        public async ValueTask DisposeAsync() { try { await tx.DisposeAsync(); } finally { await db.DisposeAsync(); } }
    }
}
