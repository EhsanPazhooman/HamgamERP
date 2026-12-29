using System;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Sales.Persistence;

// Internal transaction primitive, not an authorized API. A caller must first
// authenticate, authorize and validate the externally provisioned environment.
// Missing-key fencing is unsafe until every legacy writer is disabled or guarded.
internal sealed class CustomerCreateIntentStore(SalesOrderPersistenceContext db)
{
    private void RequireSerializableTransaction()
    {
        var transaction = db.Database.CurrentTransaction?.GetDbTransaction();
        if (transaction is null || transaction.Connection != db.Database.GetDbConnection() ||
            transaction.Connection.State != ConnectionState.Open || transaction.IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("An open serializable Sales transaction is required.");
    }

    // UPDLOCK + HOLDLOCK on the unique identity key serializes absent-key insert,
    // prepare, fence and execute on the same transaction and index range.
    internal async Task<CustomerCreateIntentRow?> LockAsync(byte[] company, byte[] hash, CancellationToken ct)
    {
        RequireSerializableTransaction();
        return await db.CustomerCreateIntents.FromSqlInterpolated($"SELECT * FROM [sales].[CustomerCreateIntents] WITH (UPDLOCK,HOLDLOCK) WHERE [Company]={company} AND [KeyHash]={hash}").SingleOrDefaultAsync(ct);
    }

    // Only invoke after the caller has proved that legacy writers are quiesced
    // and every writer now honors this same lock. No absence-based conclusion
    // is valid while an old writer can still commit without consulting it.
    internal Task<bool> FenceNewIdentityAsync(byte[] company, byte[] key, byte[] actor, Guid environment, CancellationToken ct)
    {
        if (environment == Guid.Empty) throw new ArgumentException("Invalid environment.");
        return InsertFenceAsync(company,key,actor,environment,ct);
    }

    // Empty environment identifies a legacy closure, which has no guarded
    // execution generation. Every writer rejects the durable fence.
    internal Task<bool> FenceLegacyIdentityAsync(byte[] company, byte[] key, byte[] actor, CancellationToken ct)
        => InsertFenceAsync(company,key,actor,Guid.Empty,ct);

    private async Task<bool> InsertFenceAsync(byte[] company, byte[] key, byte[] actor, Guid environment, CancellationToken ct)
    {
        if (company.Length == 0 || key.Length == 0 || actor.Length == 0) throw new ArgumentException("Invalid scope.");
        var hash = SHA256.HashData(key);
        var current = await LockAsync(company, hash, ct);
        if (current is not null) return false;
        // Existing legacy receipt must be recovered, never replaced by a negative record.
        if (await db.Requests.AnyAsync(x => x.Company == company && x.KeyHash == hash, ct)) return false;
        db.CustomerCreateIntents.Add(new CustomerCreateIntentRow { Company=company.ToArray(), KeyHash=hash, KeyBytes=key.ToArray(), Actor=actor.ToArray(), EnvironmentId=environment, State=2, Generation=1, CreatedAt=DateTimeOffset.UtcNow, ReconciledAt=DateTimeOffset.UtcNow, ReconciledBy=actor.ToArray() });
        await db.SaveChangesAsync(ct);
        return true;
    }

    internal async Task<bool> PrepareAsync(CustomerCreateIntentRow proposed, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(proposed);
        if (proposed.State != 0 || proposed.Generation != 0 || proposed.Company.Length == 0 || proposed.KeyBytes.Length == 0 || proposed.Actor.Length == 0 ||
            !SHA256.HashData(proposed.KeyBytes).SequenceEqual(proposed.KeyHash) || proposed.RequestBytes is null || proposed.BindingVersion != 1 || proposed.EnvironmentId == Guid.Empty)
            throw new ArgumentException("Invalid prepared intent.", nameof(proposed));
        var current = await LockAsync(proposed.Company, proposed.KeyHash, ct);
        if (current is not null)
            return current.State == 0 && current.Generation == 0 && current.EnvironmentId == proposed.EnvironmentId &&
                current.KeyBytes.SequenceEqual(proposed.KeyBytes) && current.Actor.SequenceEqual(proposed.Actor) &&
                current.BindingVersion == proposed.BindingVersion && current.RequestBytes is not null && current.RequestBytes.SequenceEqual(proposed.RequestBytes);
        // A historical receipt is authoritative even when no new-protocol
        // intent exists. Never manufacture a new intent over that identity.
        if (await db.Requests.AnyAsync(x => x.Company == proposed.Company && x.KeyHash == proposed.KeyHash, ct)) return false;
        db.CustomerCreateIntents.Add(proposed);
        await db.SaveChangesAsync(ct);
        return true;
    }

    internal async Task<bool> FencePreparedAsync(byte[] company, byte[] hash, byte[] key, byte[] actor, Guid environment, CancellationToken ct)
    {
        var current = await LockAsync(company, hash, ct);
        if (current is null || current.State != 0 || current.EnvironmentId != environment ||
            !current.KeyBytes.SequenceEqual(key) || !current.Actor.SequenceEqual(actor)) return false;
        current.State = 2;
        current.Generation = checked(current.Generation + 1);
        current.ReconciledBy = actor.ToArray();
        current.ReconciledAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    internal async Task<bool> IsExecutionAllowedAsync(byte[] company, byte[] hash, byte[] key, byte[] actor,
        Guid environment, long generation, int bindingVersion, byte[] request, CancellationToken ct)
    {
        var current = await LockAsync(company, hash, ct);
        return current is not null && current.State == 0 && current.EnvironmentId == environment && current.Generation == generation &&
            current.BindingVersion == bindingVersion && current.RequestBytes is not null && current.RequestBytes.SequenceEqual(request) &&
            current.KeyBytes.SequenceEqual(key) && current.Actor.SequenceEqual(actor);
    }
}
