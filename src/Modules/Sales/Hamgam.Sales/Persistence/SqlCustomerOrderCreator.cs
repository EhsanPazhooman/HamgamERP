using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Sales.Persistence;

// This explicit token is not accepted by any host endpoint yet; the guarded
// writer is inactive until the environment and all-writer gates are in place.
public sealed record CustomerCreateExecutionGuard(Guid EnvironmentId,long Generation,int BindingVersion);

// A deployment must provide a server-controlled source whose lifecycle is
// coordinated with restore and clone procedures. Client input is not authority.
public interface ICustomerCreateEnvironmentAuthority
{
    Task<bool> IsCurrentAsync(Guid environmentId,CancellationToken cancellationToken);
}

// Not registered by the host. Caller must provide trusted context and owner validation;
// this candidate is not a substitute for commit-consistent owner contracts or SQL tests.
public sealed class SqlCustomerOrderCreator(SalesOrderPersistenceContext db, ICustomerCreateEnvironmentAuthority? environmentAuthority = null) : IAtomicCustomerOrderCreator
{
    // Candidate prepare contract. Caller must authenticate and authorize first.
    public async Task<AtomicOrderCreateStatus> PrepareGuardedAsync(CompanyId company,ActorId actor,CustomerRelationshipReference relationship,IReadOnlyList<CustomerOrderLine> lines,string key,Guid environment,CancellationToken ct=default,string? notes=null)
    {
        ArgumentNullException.ThrowIfNull(company);ArgumentNullException.ThrowIfNull(actor);ArgumentNullException.ThrowIfNull(relationship);ArgumentNullException.ThrowIfNull(lines);ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if(key.Length>200 || environment==Guid.Empty)return AtomicOrderCreateStatus.RecoveryUnavailable;
        var snapshot=ValidateLines(lines);var companyKey=InternalIdentityKeyV1.Encode(company.Value);var keyBytes=EncodeStrings(key);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(environmentAuthority is null || !await environmentAuthority.IsCurrentAsync(environment,ct))return AtomicOrderCreateStatus.RecoveryUnavailable;
        var intent=new CustomerCreateIntentRow {Company=companyKey,KeyHash=SHA256.HashData(keyBytes),KeyBytes=keyBytes,Actor=InternalIdentityKeyV1.Encode(actor.Value),RequestBytes=EncodeRequest(relationship,snapshot,notes),BindingVersion=1,EnvironmentId=environment,Generation=0,State=0,CreatedAt=DateTimeOffset.UtcNow};
        if(!await new CustomerCreateIntentStore(db).PrepareAsync(intent,ct))return AtomicOrderCreateStatus.Conflict;
        await tx.CommitAsync(ct);return AtomicOrderCreateStatus.Prepared;
    }
    public async Task<AtomicOrderCreateResult> RecoverGuardedAsync(CompanyId company,ActorId actor,string key,Guid environment,CancellationToken ct=default)
    {
        ArgumentNullException.ThrowIfNull(company);ArgumentNullException.ThrowIfNull(actor);ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if(key.Length>200 || environment==Guid.Empty)return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        var owner=InternalIdentityKeyV1.Encode(company.Value);var bytes=EncodeStrings(key);var hash=SHA256.HashData(bytes);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(environmentAuthority is null || !await environmentAuthority.IsCurrentAsync(environment,ct))return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        var intent=await new CustomerCreateIntentStore(db).LockAsync(owner,hash,ct);
        if(intent is null || intent.EnvironmentId!=environment || !intent.KeyBytes.SequenceEqual(bytes) || !intent.Actor.SequenceEqual(InternalIdentityKeyV1.Encode(actor.Value)))return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        if(intent.State==0)return new(AtomicOrderCreateStatus.Prepared);
        if(intent.State==2)return new(AtomicOrderCreateStatus.Fenced);
        if(intent.State!=1 || intent.RequestBytes is null)return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        var prior=await db.Requests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct);
        if(prior is null || prior.Actor is null || !prior.Actor.SequenceEqual(intent.Actor) || !prior.KeyBytes.SequenceEqual(bytes) || !prior.RequestBytes.SequenceEqual(intent.RequestBytes) || prior.OriginalVersion is not {Length:8})return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        try {
            var (relationship,lines,notes)=DecodeRequest(prior.RequestBytes);
            if(!EncodeRequest(relationship,lines,notes).SequenceEqual(prior.RequestBytes))return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            var header=await db.Headers.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Id==prior.OrderId,ct);
            if(header is null || header.NumberSequence<1)return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            var original=Construct(InternalIdentityKeyV1.Decode(header.Id),company,relationship,header.NumberSequence,lines,notes);
            await tx.CommitAsync(ct);return new(AtomicOrderCreateStatus.Replayed,original,new(Convert.ToBase64String(prior.OriginalVersion)));
        } catch(Exception e) when(e is ArgumentException or EndOfStreamException or IOException or OverflowException){return new(AtomicOrderCreateStatus.RecoveryUnavailable);}
    }
    // Internal candidate only; no host route grants reconciliation permission.
    // Missing identities remain unknown until all-writer and administration
    // controls establish that the negative-identity procedure is safe.
    internal async Task<AtomicOrderCreateStatus> FencePreparedGuardedAsync(CompanyId company,ActorId actor,string key,Guid environment,CancellationToken ct=default)
    {
        ArgumentNullException.ThrowIfNull(company);ArgumentNullException.ThrowIfNull(actor);ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if(key.Length>200 || environment==Guid.Empty)return AtomicOrderCreateStatus.RecoveryUnavailable;
        var owner=InternalIdentityKeyV1.Encode(company.Value);var bytes=EncodeStrings(key);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        if(environmentAuthority is null || !await environmentAuthority.IsCurrentAsync(environment,ct))return AtomicOrderCreateStatus.RecoveryUnavailable;
        var hash=SHA256.HashData(bytes);var actorBytes=InternalIdentityKeyV1.Encode(actor.Value);var store=new CustomerCreateIntentStore(db);
        if(!await store.FencePreparedAsync(owner,hash,bytes,actorBytes,environment,ct))
        {
            var existing=await store.LockAsync(owner,hash,ct);
            if(existing is null || existing.State!=1 || existing.EnvironmentId!=environment || !existing.KeyBytes.SequenceEqual(bytes) || !existing.Actor.SequenceEqual(actorBytes) || existing.RequestBytes is null)return AtomicOrderCreateStatus.RecoveryUnavailable;
            var receipt=await db.Requests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct);
            if(receipt is null || receipt.Actor is null || !receipt.Actor.SequenceEqual(actorBytes) || !receipt.KeyBytes.SequenceEqual(bytes) || !receipt.RequestBytes.SequenceEqual(existing.RequestBytes) || receipt.OriginalVersion is not {Length:8})return AtomicOrderCreateStatus.RecoveryUnavailable;
            try {var (relationship,lines,notes)=DecodeRequest(receipt.RequestBytes);if(!EncodeRequest(relationship,lines,notes).SequenceEqual(receipt.RequestBytes))return AtomicOrderCreateStatus.RecoveryUnavailable;}
            catch(Exception e) when(e is ArgumentException or EndOfStreamException or IOException or OverflowException){return AtomicOrderCreateStatus.RecoveryUnavailable;}
            if(!await db.Headers.AsNoTracking().AnyAsync(x=>x.Company==owner && x.Id==receipt.OrderId,ct))return AtomicOrderCreateStatus.RecoveryUnavailable;
            await tx.CommitAsync(ct);return AtomicOrderCreateStatus.Replayed;
        }
        await tx.CommitAsync(ct);return AtomicOrderCreateStatus.Fenced;
    }
    // Read-only recovery: missing evidence is not proof of failure and never triggers creation.
    // Caller must establish and authorize the Company and Actor before calling this method.
    public async Task<AtomicOrderCreateResult> RecoverEmptyAsync(CompanyId company,
        CustomerRelationshipReference relationship, string key, CancellationToken ct = default)
        => await RecoverAsync(company, relationship, [], key, ct);

    // Reconstruct the original creation result from the matching request, not the
    // order's current mutable lines or relationship. This performs no writes.
    public async Task<AtomicOrderCreateResult> RecoverAsync(CompanyId company,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key, CancellationToken ct = default)
        => await RecoverMatchingAsync(company,null,relationship,lines,key,ct);

    public async Task<AtomicOrderCreateResult> RecoverMatchingAsync(CompanyId company,ActorId? actor,
        CustomerRelationshipReference relationship,IReadOnlyList<CustomerOrderLine> lines,string key,CancellationToken ct=default,string? notes=null)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(relationship);
        ArgumentNullException.ThrowIfNull(lines); ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var snapshot = ValidateLines(lines);
        notes = CustomerOrder.NormalizeNotes(notes);
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        var keyBytes = EncodeStrings(key); var hash = SHA256.HashData(keyBytes);
        var requestBytes = EncodeRequest(relationship, snapshot, notes);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var previous = await db.Requests.AsNoTracking().SingleOrDefaultAsync(x => x.Company == companyKey && x.KeyHash == hash, ct);
        if (previous is null) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        if(actor is not null && previous.Actor is null)return new(AtomicOrderCreateStatus.LegacyRecoveryUnavailable);
        if(actor is not null && !previous.Actor!.SequenceEqual(InternalIdentityKeyV1.Encode(actor.Value)))return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        if (!previous.KeyBytes.SequenceEqual(keyBytes) || !previous.RequestBytes.SequenceEqual(requestBytes))
            return new(AtomicOrderCreateStatus.Conflict);
        if(previous.OriginalVersion is not {Length:8}) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        var original = await db.Headers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == previous.OrderId && x.Company == companyKey, ct);
        if (original is null) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        var replay = Construct(InternalIdentityKeyV1.Decode(original.Id), company, relationship, original.NumberSequence, snapshot, notes);
        await transaction.CommitAsync(ct);
        return new(AtomicOrderCreateStatus.Replayed, replay,new(Convert.ToBase64String(previous.OriginalVersion)));
    }

    // Actor-scoped key lookup reconstructs the original result only from durable owner evidence.
    public Task<AtomicOrderCreateResult> RecoverByActorAndKeyAsync(CompanyId company,ActorId actor,string key,CancellationToken ct=default)
        => ReconcileByActorAndKeyAsync(company,actor,key,closeUnused:false,ct);

    // The application authorizes closure separately. Receipt lookup and fence
    // insertion share the key lock used by both creation paths and Prepare.
    internal Task<AtomicOrderCreateResult> CloseLegacyByActorAndKeyAsync(CompanyId company,ActorId actor,string key,CancellationToken ct)
        => ReconcileByActorAndKeyAsync(company,actor,key,closeUnused:true,ct);

    private async Task<AtomicOrderCreateResult> ReconcileByActorAndKeyAsync(CompanyId company,ActorId actor,string key,bool closeUnused,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(company);ArgumentNullException.ThrowIfNull(actor);ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if(key.Length>200)return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        var owner=InternalIdentityKeyV1.Encode(company.Value);var actorBytes=InternalIdentityKeyV1.Encode(actor.Value);
        var keyBytes=EncodeStrings(key);var hash=SHA256.HashData(keyBytes);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        var store=new CustomerCreateIntentStore(db);
        var intent=await store.LockAsync(owner,hash,ct);
        if(intent is not null && (!intent.KeyBytes.SequenceEqual(keyBytes) || !intent.Actor.SequenceEqual(actorBytes)))
            return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        var prior=await db.Requests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct);
        if(prior is null){
            if(intent is {State:2,Generation:>0,ReconciledAt:not null} && intent.ReconciledBy?.SequenceEqual(actorBytes)==true)
                return new(AtomicOrderCreateStatus.Fenced);
            if(intent is not null || !closeUnused || !await store.FenceLegacyIdentityAsync(owner,keyBytes,actorBytes,ct))
                return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            await tx.CommitAsync(ct);
            return new(AtomicOrderCreateStatus.Fenced);
        }
        if(!prior.KeyBytes.SequenceEqual(keyBytes) ||
            (intent is not null && (intent.State!=1 || intent.RequestBytes?.SequenceEqual(prior.RequestBytes)!=true)))
            return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        if(prior.Actor is null)return new(AtomicOrderCreateStatus.LegacyRecoveryUnavailable);
        if(!prior.Actor.SequenceEqual(actorBytes) || prior.OriginalVersion is not {Length:8})return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        try {
            var (relationship,lines,notes)=DecodeRequest(prior.RequestBytes);
            if(!EncodeRequest(relationship,lines,notes).SequenceEqual(prior.RequestBytes))return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            var header=await db.Headers.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Id==prior.OrderId,ct);
            if(header is null || header.NumberSequence<1)return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            var order=Construct(InternalIdentityKeyV1.Decode(header.Id),company,relationship,header.NumberSequence,lines,notes);
            await tx.CommitAsync(ct);return new(AtomicOrderCreateStatus.Replayed,order,new(Convert.ToBase64String(prior.OriginalVersion)));
        } catch(Exception ex) when(ex is ArgumentException or EndOfStreamException or IOException or OverflowException) {return new(AtomicOrderCreateStatus.RecoveryUnavailable);}
    }

    public async Task<CustomerOrder?> FindOpenByIdAsync(CompanyId company, CustomerOrderId id, CancellationToken ct = default)
    {
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        var idKey = InternalIdentityKeyV1.Encode(id.Value);
        var header = await db.Headers.AsNoTracking().SingleOrDefaultAsync(x => x.Company == companyKey && x.Id == idKey, ct);
        if (header is null) return null;
        if (header.State != (int)CustomerOrderState.Open) throw new InvalidOperationException("Lifecycle fact rehydration is not implemented.");
        var rows = await db.Lines.AsNoTracking().Where(x => x.OrderId == idKey).OrderBy(x => x.Position).ToArrayAsync(ct);
        var previousPosition = -1;
        var lines = rows.Select(row =>
        {
            if (row.Position < 0 || row.Position <= previousPosition || row.QuantityBits.Length != 16) throw new InvalidOperationException("Corrupt Customer Order line.");
            previousPosition = row.Position;
            using var reader = new BinaryReader(new MemoryStream(row.QuantityBits));
            var amount = new decimal(new[] { reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32() });
            return new CustomerOrderLine(new(InternalIdentityKeyV1.Decode(row.LineId)), new(InternalIdentityKeyV1.Decode(row.Product)),
                new Quantity(amount, new UomId(InternalIdentityKeyV1.Decode(row.Uom))), row.ReadBundle());
        }).ToArray();
        return Construct(id.Value, company, new(InternalIdentityKeyV1.Decode(header.Relationship)), header.NumberSequence, lines, header.Notes);
    }

    public async Task<AtomicOrderCreateResult> CreateAsync(CompanyId company, CustomerOrderId orderId,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key,
        Func<CancellationToken, Task<bool>> validateOwnerReferences, CancellationToken ct = default)
        => await CreateWithActorAsync(company,orderId,relationship,lines,key,validateOwnerReferences,null,ct);

    public Task<AtomicOrderCreateResult> CreateAsync(CompanyId company, CustomerOrderId orderId,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key,
        Func<CancellationToken, Task<bool>> validateOwnerReferences, CancellationToken ct, string? notes)
        => CreateWithActorAsync(company,orderId,relationship,lines,key,validateOwnerReferences,null,ct,notes);

    public async Task<AtomicOrderCreateResult> CreateWithActorAsync(CompanyId company, CustomerOrderId orderId,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key,
        Func<CancellationToken, Task<bool>> validateOwnerReferences,ActorId? actor,CancellationToken ct = default,string? notes=null)
        => await CreateCoreAsync(company,orderId,relationship,lines,key,validateOwnerReferences,actor,null,ct,notes);

    public async Task<AtomicOrderCreateResult> CreateGuardedWithActorAsync(CompanyId company, CustomerOrderId orderId,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key,
        Func<CancellationToken, Task<bool>> validateOwnerReferences,ActorId actor,CustomerCreateExecutionGuard guard,CancellationToken ct = default,string? notes=null)
        => await CreateCoreAsync(company,orderId,relationship,lines,key,validateOwnerReferences,actor,guard,ct,notes);

    private async Task<AtomicOrderCreateResult> CreateCoreAsync(CompanyId company, CustomerOrderId orderId,
        CustomerRelationshipReference relationship, IReadOnlyList<CustomerOrderLine> lines, string key,
        Func<CancellationToken, Task<bool>> validateOwnerReferences,ActorId? actor,CustomerCreateExecutionGuard? guard,CancellationToken ct,string? notes)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(orderId);
        ArgumentNullException.ThrowIfNull(relationship); ArgumentNullException.ThrowIfNull(lines);
        ArgumentException.ThrowIfNullOrWhiteSpace(key); ArgumentNullException.ThrowIfNull(validateOwnerReferences);
        var snapshot = ValidateLines(lines);
        notes = CustomerOrder.NormalizeNotes(notes);
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        var keyBytes = EncodeStrings(key); var requestBytes = EncodeRequest(relationship, snapshot, notes);
        var hash = SHA256.HashData(keyBytes);
        // Caller-owned EF transactions are never committed or disposed here.
        await using var owned = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct) : null;
        var transaction = db.Database.CurrentTransaction ?? throw new InvalidOperationException("An active transaction is required.");
        var underlying = transaction.GetDbTransaction();
        if (underlying.Connection != db.Database.GetDbConnection() || underlying.Connection.State != ConnectionState.Open || underlying.IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("An open serializable transaction on the Sales connection is required.");
        // Legacy requests have no generation proof. Once an environment marker
        // exists, fail closed rather than permit an unscoped writer through a
        // retirement or generation transition. The key-range lock also prevents
        // initial provisioning from racing an already-running legacy write.
        if (guard is null && await db.CustomerCreateEnvironments.FromSqlRaw("SELECT * FROM [sales].[CustomerCreateEnvironment] WITH (HOLDLOCK) WHERE [Id]=1").AsNoTracking().AnyAsync(ct))
            return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        // The environment marker is acquired before the intent lock. Retirement
        // updates that marker and waits for all guarded executions to finish.
        if (guard is not null && (actor is null || guard.EnvironmentId == Guid.Empty || guard.BindingVersion != 1 || environmentAuthority is null || !await environmentAuthority.IsCurrentAsync(guard.EnvironmentId,ct)))
            return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        // Every supported SQL creation path must acquire the same key-range
        // lock, including legacy calls. An existing intent cannot be executed
        // through an older endpoint that does not carry the guard.
        CustomerCreateIntentRow? guardedIntent = await new CustomerCreateIntentStore(db).LockAsync(companyKey,hash,ct);
        if (guard is null && guardedIntent is not null) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        if (guard is not null)
        {
            if (actor is null) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            if (guardedIntent is null || guardedIntent.State is not (0 or 1) || guardedIntent.EnvironmentId != guard.EnvironmentId || guardedIntent.Generation != guard.Generation ||
                guardedIntent.BindingVersion != guard.BindingVersion || guardedIntent.RequestBytes is null || !guardedIntent.RequestBytes.SequenceEqual(requestBytes) ||
                !guardedIntent.KeyBytes.SequenceEqual(keyBytes) || !guardedIntent.Actor.SequenceEqual(InternalIdentityKeyV1.Encode(actor.Value)))
                return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        }
        var counter = await db.Counters.SingleOrDefaultAsync(x => x.Company == companyKey, ct);
        var previous = await db.Requests.SingleOrDefaultAsync(x => x.Company == companyKey && x.KeyHash == hash, ct);
        if (previous is not null)
        {
            if (guardedIntent is not null && guardedIntent.State != 1) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            if(actor is not null && previous.Actor is null)return new(AtomicOrderCreateStatus.LegacyRecoveryUnavailable);
            if(actor is not null && !previous.Actor!.SequenceEqual(InternalIdentityKeyV1.Encode(actor.Value)))return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            if (!previous.KeyBytes.SequenceEqual(keyBytes) || !previous.RequestBytes.SequenceEqual(requestBytes))
                return new(AtomicOrderCreateStatus.Conflict);
            if(previous.OriginalVersion is not {Length:8}) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
            var original = await db.Headers.SingleAsync(x => x.Id == previous.OrderId && x.Company == companyKey, ct);
            var replay = Construct(InternalIdentityKeyV1.Decode(original.Id), company, relationship, original.NumberSequence, snapshot, notes);
            if (owned is null) return new(AtomicOrderCreateStatus.PendingCommit);
            try { await owned.CommitAsync(ct); }
            catch(OperationCanceledException) { return new(AtomicOrderCreateStatus.PendingCommit); }
            return new(AtomicOrderCreateStatus.Replayed, replay,new(Convert.ToBase64String(previous.OriginalVersion)));
        }
        if (guardedIntent is not null && guardedIntent.State != 0) return new(AtomicOrderCreateStatus.RecoveryUnavailable);
        if (!await validateOwnerReferences(ct)) return new(AtomicOrderCreateStatus.ReferenceUnavailable);
        if (counter?.LastNumber == long.MaxValue) return new(AtomicOrderCreateStatus.NumberExhausted);
        var number = (counter?.LastNumber ?? 0) + 1;
        if (counter is null) db.Counters.Add(new SalesNumberCounter { Company = companyKey, LastNumber = number });
        else counter.LastNumber = number;
        var idBytes = InternalIdentityKeyV1.Encode(orderId.Value);
        var newHeader=new SalesOrderHeader { Id = idBytes, Company = companyKey, Relationship = InternalIdentityKeyV1.Encode(relationship.Value), NumberSequence = number, State = 0, Notes = notes };
        db.Headers.Add(newHeader);
        for (var i = 0; i < snapshot.Length; i++)
        {
            var line = snapshot[i];
            db.Lines.Add(new SalesOrderLine { OrderId = idBytes, Position = i, LineId = InternalIdentityKeyV1.Encode(line.Id.Value),
                Product = InternalIdentityKeyV1.Encode(line.Product.Value), Uom = InternalIdentityKeyV1.Encode(line.Quantity.Uom.Value),
                QuantityBits = DecimalBytes(line.Quantity.Amount), BundleGroupId = line.Bundle?.GroupId, BundleCode = line.Bundle?.Code, BundleName = line.Bundle?.Name });
        }
        await db.SaveChangesAsync(ct);
        // Read the owner's rows within the same transaction before committing.
        // This establishes that the staged header and complete line set agree with
        // the decided result; it is not evidence that the later commit succeeded.
        var expected=Construct(orderId.Value, company, relationship, number, snapshot, notes);
        var saved=await FindOpenByIdAsync(company,orderId,ct);
        if(saved is null || saved.Id!=expected.Id || saved.Company!=expected.Company || saved.Relationship!=expected.Relationship ||
            saved.BusinessNumber!=expected.BusinessNumber || saved.State!=CustomerOrderState.Open || saved.Notes!=expected.Notes || !saved.Lines.SequenceEqual(expected.Lines))
            throw new InvalidOperationException("Customer Order owner readback differs from the creation result.");
        if(newHeader.Version is not {Length:8}) throw new InvalidOperationException("Customer Order version is unavailable.");
        var originalVersion=newHeader.Version.ToArray();
        db.Requests.Add(new SalesCreateRequest { Company=companyKey,KeyHash=hash,KeyBytes=keyBytes,RequestBytes=requestBytes,OrderId=idBytes,OriginalVersion=originalVersion,Actor=actor is null?null:InternalIdentityKeyV1.Encode(actor.Value),CommittedAt=DateTimeOffset.UtcNow });
        if (guard is not null)
        {
            guardedIntent!.State = 1;
        }
        await db.SaveChangesAsync(ct);
        if (owned is null) return new(AtomicOrderCreateStatus.PendingCommit);
        // Cancellation during Commit cannot distinguish a rollback from a commit
        // acknowledged too late; force recovery with the original key.
        try { await owned.CommitAsync(ct); }
        catch(OperationCanceledException) { return new(AtomicOrderCreateStatus.PendingCommit); }
        return new(AtomicOrderCreateStatus.Created, saved,new(Convert.ToBase64String(originalVersion)));
    }

    private static CustomerOrder Construct(string id, CompanyId company, CustomerRelationshipReference relationship, long number, CustomerOrderLine[] lines, string? notes)
    {
        var order = new CustomerOrder(new(id), company, relationship, new(CustomerOrderNumberPolicy.Format(number)), notes);
        foreach (var line in lines) order = order.AddLine(line);
        return order;
    }

    private static CustomerOrderLine[] ValidateLines(IReadOnlyList<CustomerOrderLine> lines)
    {
        var snapshot = lines.ToArray();
        if (snapshot.Any(x => x is null) || snapshot.Select(x => x.Id).Distinct().Count() != snapshot.Length ||
            !CustomerOrderBundle.HasConsistentSnapshots(snapshot))
            throw new ArgumentException("Invalid lines or inconsistent bundle snapshots.", nameof(lines));
        return snapshot;
    }

    internal static byte[] EncodeRequest(CustomerRelationshipReference relationship, CustomerOrderLine[] lines, string? notes = null)
    {
        using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream);
        notes = CustomerOrder.NormalizeNotes(notes);
        // Keep prior encodings for independent-only requests, including notes.
        var grouped = lines.Any(line => line.Bundle is not null);
        writer.Write((byte)(grouped ? 3 : notes is null ? 1 : 2)); WriteString(writer, relationship.Value); writer.Write(lines.Length);
        foreach (var line in lines) { WriteString(writer, line.Id.Value); WriteString(writer, line.Product.Value); WriteString(writer, line.Quantity.Uom.Value); writer.Write(DecimalBytes(line.Quantity.Amount)); }
        if (grouped)
        {
            foreach (var line in lines)
            {
                writer.Write(line.Bundle is not null);
                if (line.Bundle is not { } bundle) continue;
                writer.Write(bundle.GroupId.ToByteArray());
                WriteString(writer, bundle.Code);
                WriteString(writer, bundle.Name);
            }
            writer.Write(notes is not null);
        }
        if (notes is not null) WriteString(writer, notes);
        return stream.ToArray();
    }
    private static (CustomerRelationshipReference Relationship,CustomerOrderLine[] Lines,string? Notes) DecodeRequest(byte[] value)
    {
        using var stream=new MemoryStream(value,false);using var reader=new BinaryReader(stream);
        var version=reader.ReadByte();
        if(version is not (1 or 2 or 3))throw new InvalidDataException("Unsupported request encoding.");
        string ReadString(int max=128) {var length=reader.ReadInt32();if(length<1 || length>max || length>(stream.Length-stream.Position)/2)throw new InvalidDataException("Invalid identity.");var chars=new char[length];for(var i=0;i<length;i++)chars[i]=(char)reader.ReadUInt16();return new string(chars);}
        var relationship=new CustomerRelationshipReference(ReadString());var count=reader.ReadInt32();if(count<0 || count>10000 || count>(stream.Length-stream.Position)/28)throw new InvalidDataException("Invalid line count.");
        var lines=new CustomerOrderLine[count];for(var i=0;i<count;i++){var id=new CustomerOrderLineId(ReadString());var product=new CustomerOrderProductReference(ReadString());var uom=new UomId(ReadString());var amount=new decimal([reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32()]);lines[i]=new(id,product,new Quantity(amount,uom));}
        if (version == 3)
        {
            for (var i = 0; i < lines.Length; i++)
            {
                if (!reader.ReadBoolean()) continue;
                var bundle = new CustomerOrderBundle(new Guid(reader.ReadBytes(16)), ReadString(100), ReadString(200));
                var line = lines[i];
                lines[i] = new(line.Id, line.Product, line.Quantity, bundle);
            }
        }
        var notes = version == 2 || (version == 3 && reader.ReadBoolean()) ? ReadString(int.MaxValue) : null;
        if(stream.Position!=stream.Length)throw new InvalidDataException("Unexpected request data.");return (relationship,ValidateLines(lines),notes);
    }
    private static byte[] EncodeStrings(string value) { using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream); WriteString(writer, value); return stream.ToArray(); }
    private static void WriteString(BinaryWriter writer, string value) { writer.Write(value.Length); foreach (var c in value) writer.Write((ushort)c); }
    private static byte[] DecimalBytes(decimal value) { using var stream = new MemoryStream(); using var writer = new BinaryWriter(stream); foreach (var part in decimal.GetBits(value)) writer.Write(part); return stream.ToArray(); }
}
