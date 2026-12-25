using System;
using System.Data;
using System.Data.Common;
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

public enum SqlMaintenanceStatus { Committed, Replayed, IdempotencyConflict, NotFound, Stale, Rejected, InvalidReference, TechnicalFailure, UnknownOutcome, InProgress, NotApplied, RecoveryUnavailable }
public sealed record SqlMaintenanceResult(SqlMaintenanceStatus Status, CustomerOrder? Order = null, CustomerOrderVersion? Version = null);

// Unregistered candidate: reference validation must use the supplied transaction,
// including Party, Product and any required UoM facts. The caller must authorize
// Company and Actor independently. This class owns and commits its transaction.
public sealed class SqlCustomerOrderMaintenance(SalesOrderPersistenceContext db)
{
    // Replay, eligibility and result retention are supplied by approved owner
    // bindings and must use this transaction. This writer never chooses their policy.
    public async Task<SqlMaintenanceResult> AcceptAsync(CompanyId company, ActorId actor, CustomerOrderId id, CustomerOrderVersion version, string idempotencyKey,
        Func<DbTransaction,CancellationToken,Task<bool>> begin,
        Func<CustomerOrder,CancellationToken,Task<CustomerOrder?>> decide,
        Func<DbTransaction,CustomerOrder,CancellationToken,Task<bool>> validate,
        Func<DbTransaction,CustomerOrder,CustomerOrderVersion,CancellationToken,Task> complete,CancellationToken ct=default,AcceptancePricing? pricing=null)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(begin); ArgumentNullException.ThrowIfNull(decide); ArgumentNullException.ThrowIfNull(validate); ArgumentNullException.ThrowIfNull(complete);
        if(string.IsNullOrWhiteSpace(version.OpaqueValue)) throw new ArgumentException("Version is required.",nameof(version));
        ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        if(db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) throw new InvalidOperationException("An empty context without an active transaction is required.");
        var committing=false;
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); var sql=tx.GetDbTransaction();
            var owner=InternalIdentityKeyV1.Encode(company.Value); var key=InternalIdentityKeyV1.Encode(id.Value);
            var keyBytes=Encode(idempotencyKey); var requestBytes=AcceptanceRequest(id,version,pricing); var keyHash=SHA256.HashData(keyBytes);
            if(!await LockAcceptanceKeyAsync(sql,owner,keyBytes,ct)) return new(SqlMaintenanceStatus.InProgress);
            var prior=await ReadAcceptanceReplayAsync(owner,key,keyHash,keyBytes,requestBytes,actor,ct);
            if(prior is not null) return prior;
            var closed=await ReadClosedAcceptanceAsync(owner,key,keyHash,keyBytes,requestBytes,actor,ct);
            if(closed is not null) return closed;
            if(!await begin(sql,ct)) return new(SqlMaintenanceStatus.Rejected);
            var header=await db.Headers.SingleOrDefaultAsync(x=>x.Company==owner && x.Id==key,ct);
            if(header is null) return new(SqlMaintenanceStatus.NotFound);
            var lines=await db.Lines.Where(x=>x.OrderId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var facts=await db.Facts.AsNoTracking().Where(x=>x.OrderId==key).ToArrayAsync(ct);
            var current=CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(header,lines,facts));
            if(!StringComparer.Ordinal.Equals(current.Version.OpaqueValue,version.OpaqueValue)) return new(SqlMaintenanceStatus.Stale);
            if(current.Order.State!=CustomerOrderState.Open) return new(SqlMaintenanceStatus.Rejected);
            var accepted=await decide(current.Order,ct); if(accepted is null) return new(SqlMaintenanceStatus.Rejected);
            if(accepted.Company!=company || accepted.Id!=id || accepted.State!=CustomerOrderState.Accepted || accepted.Acceptance?.Actor!=actor ||
                accepted.Relationship!=current.Order.Relationship || accepted.BusinessNumber!=current.Order.BusinessNumber || !accepted.Lines.SequenceEqual(current.Order.Lines) || !AcceptancePricing.Equal(accepted.Pricing,pricing))
                throw new InvalidOperationException("Acceptance must preserve source material and record the decision.");
            if(!await validate(sql,accepted,ct)) return new(SqlMaintenanceStatus.InvalidReference);
            CustomerOrderWritePreparation.Stage(db,header,lines,facts,company,id,version,accepted);
            await db.SaveChangesAsync(ct);
            var savedHeader=await db.Headers.AsNoTracking().SingleAsync(x=>x.Company==owner && x.Id==key,ct);
            var savedLines=await db.Lines.AsNoTracking().Where(x=>x.OrderId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var savedFacts=await db.Facts.AsNoTracking().Where(x=>x.OrderId==key).ToArrayAsync(ct);
            var saved=CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(savedHeader,savedLines,savedFacts));
            if(saved.Order.Id!=accepted.Id || saved.Order.Company!=company || saved.Order.State!=CustomerOrderState.Accepted || saved.Order.Acceptance!=accepted.Acceptance ||
                saved.Order.BusinessNumber!=accepted.BusinessNumber || saved.Order.Relationship!=accepted.Relationship || !saved.Order.Lines.SequenceEqual(accepted.Lines) || !AcceptancePricing.Equal(saved.Order.Pricing,accepted.Pricing) || string.IsNullOrWhiteSpace(saved.Version.OpaqueValue))
                throw new InvalidOperationException("Acceptance readback differs from the decision.");
            await complete(sql,saved.Order,saved.Version,ct);
            var resultBytes=Convert.FromBase64String(saved.Version.OpaqueValue);
            if(resultBytes.Length!=8) throw new InvalidOperationException("Invalid acceptance result version.");
            db.AcceptanceRequests.Add(new SalesAcceptanceRequest { Company=owner,KeyHash=keyHash,KeyBytes=keyBytes,RequestBytes=requestBytes,OrderId=key,ResultVersion=resultBytes,CommittedAt=DateTimeOffset.UtcNow });
            await db.SaveChangesAsync(ct);
            committing=true; await tx.CommitAsync(ct);
            return new(SqlMaintenanceStatus.Committed,saved.Order,saved.Version);
        }
        catch(DbUpdateConcurrencyException) when(!committing) { return new(SqlMaintenanceStatus.Stale); }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception) { return new(committing?SqlMaintenanceStatus.UnknownOutcome:SqlMaintenanceStatus.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
    }
    // Recovery only reads existing evidence. An absent record never triggers a
    // new acceptance or proves the original transaction rolled back.
    public async Task<SqlMaintenanceResult> RecoverAcceptanceAsync(CompanyId company,ActorId actor,CustomerOrderId id,CustomerOrderVersion version,string idempotencyKey,CancellationToken ct=default,bool closeUnused=false,AcceptancePricing? pricing=null)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(version);
        ArgumentException.ThrowIfNullOrWhiteSpace(version.OpaqueValue); ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
        if(db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) throw new InvalidOperationException("An empty context without an active transaction is required.");
        var committing=false;
        try {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var owner=InternalIdentityKeyV1.Encode(company.Value); var target=InternalIdentityKeyV1.Encode(id.Value);
            var keyBytes=Encode(idempotencyKey); var hash=SHA256.HashData(keyBytes); var request=AcceptanceRequest(id,version,pricing);
            if(!await LockAcceptanceKeyAsync(tx.GetDbTransaction(),owner,keyBytes,ct)) return new(SqlMaintenanceStatus.InProgress);
            var prior=await ReadAcceptanceReplayAsync(owner,target,hash,keyBytes,request,actor,ct);
            if(prior is not null) return prior;
            var closed=await ReadClosedAcceptanceAsync(owner,target,hash,keyBytes,request,actor,ct);
            if(closed is not null) return closed;
            if(!closeUnused) return new(SqlMaintenanceStatus.UnknownOutcome);
            if(!await db.Headers.AsNoTracking().AnyAsync(x=>x.Company==owner && x.Id==target,ct)) return new(SqlMaintenanceStatus.NotFound);
            db.ClosedAcceptanceKeys.Add(new() {Company=owner,KeyHash=hash,KeyBytes=keyBytes,RequestBytes=request,OrderId=target,Actor=InternalIdentityKeyV1.Encode(actor.Value),ClosedAt=DateTimeOffset.UtcNow});
            await db.SaveChangesAsync(ct); committing=true; await tx.CommitAsync(ct);
            return new(SqlMaintenanceStatus.NotApplied);
        } catch(OperationCanceledException) when(!committing) { throw; } catch(Exception) { return new(committing?SqlMaintenanceStatus.UnknownOutcome:SqlMaintenanceStatus.RecoveryUnavailable); }
        finally { db.ChangeTracker.Clear(); }
    }
    private async Task<SqlMaintenanceResult?> ReadClosedAcceptanceAsync(byte[] owner,byte[] target,byte[] hash,byte[] key,byte[] request,ActorId actor,CancellationToken ct)
    {
        var row=await db.ClosedAcceptanceKeys.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct);
        if(row is null) return null;
        if(!row.Actor.SequenceEqual(InternalIdentityKeyV1.Encode(actor.Value))) return new(SqlMaintenanceStatus.UnknownOutcome);
        return new(row.KeyBytes.SequenceEqual(key) && row.RequestBytes.SequenceEqual(request) && row.OrderId.SequenceEqual(target)
            ? SqlMaintenanceStatus.NotApplied : SqlMaintenanceStatus.IdempotencyConflict);
    }

    // The existing receipt identity is Company + operation + exact key. All writers,
    // reads and closures must share this transaction-owned lock, including other actors.
    internal static async Task<bool> LockAcceptanceKeyAsync(DbTransaction tx,byte[] owner,byte[] key,CancellationToken ct)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(owner); hash.AppendData(key);
        await using var command=tx.Connection!.CreateCommand(); command.Transaction=tx;
        command.CommandText="DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource=@resource,@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=0; SELECT @result;";
        var parameter=command.CreateParameter(); parameter.ParameterName="@resource"; parameter.Value="CustomerOrderAcceptance:"+Convert.ToHexString(hash.GetHashAndReset()); command.Parameters.Add(parameter);
        var result=(int)(await command.ExecuteScalarAsync(ct) ?? -999);
        if(result>=0) return true;
        if(result==-1) return false;
        ct.ThrowIfCancellationRequested(); throw new InvalidOperationException("Acceptance command lock unavailable.");
    }
    private async Task<SqlMaintenanceResult?> ReadAcceptanceReplayAsync(byte[] owner,byte[] key,byte[] keyHash,byte[] keyBytes,byte[] requestBytes,ActorId actor,CancellationToken ct)
    {
        var prior=await db.AcceptanceRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==keyHash,ct);
        if(prior is null) return null;
        if(prior.ResultVersion is not {Length:8}) return new(SqlMaintenanceStatus.UnknownOutcome);
        var original=prior.OrderId;
        var header=await db.Headers.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.Id==original,ct);
        if(header is null) return new(SqlMaintenanceStatus.UnknownOutcome);
        var lines=await db.Lines.AsNoTracking().Where(x=>x.OrderId==original).OrderBy(x=>x.Position).ToArrayAsync(ct);
        var facts=await db.Facts.AsNoTracking().Where(x=>x.OrderId==original).ToArrayAsync(ct);
        var restored=CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(header,lines,facts));
        if(restored.Order.State!=CustomerOrderState.Accepted || restored.Order.Acceptance?.Actor!=actor) return new(SqlMaintenanceStatus.UnknownOutcome);
        if(!prior.KeyBytes.SequenceEqual(keyBytes) || !prior.RequestBytes.SequenceEqual(requestBytes) || !original.SequenceEqual(key)) return new(SqlMaintenanceStatus.IdempotencyConflict);
        return new(SqlMaintenanceStatus.Replayed,restored.Order,new(Convert.ToBase64String(prior.ResultVersion)));
    }
    // Versioned exact UTF-16 code-unit encoding avoids culture-dependent request matching.
    private static byte[] AcceptanceRequest(CustomerOrderId id, CustomerOrderVersion version, AcceptancePricing? pricing) => pricing is null ? Encode(id.Value,version.OpaqueValue) : Encode(id.Value,version.OpaqueValue,pricing.Encode());
    internal static byte[] Encode(params string[] values)
    {
        using var stream=new MemoryStream(); using var writer=new BinaryWriter(stream);
        writer.Write((byte)1); foreach(var value in values) { writer.Write(value.Length); foreach(var c in value) writer.Write((ushort)c); }
        return stream.ToArray();
    }
    public async Task<SqlMaintenanceResult> ExecuteAsync(CompanyId company, CustomerOrderId id,
        CustomerOrderVersion version, Func<CustomerOrder, CancellationToken, Task<CustomerOrder?>> change,
        Func<DbTransaction, CustomerOrder, CancellationToken, Task<bool>> validateReferences, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(version); ArgumentNullException.ThrowIfNull(change);
        ArgumentNullException.ThrowIfNull(validateReferences);
        if (string.IsNullOrWhiteSpace(version.OpaqueValue)) throw new ArgumentException("Version is required.", nameof(version));
        if (db.Database.CurrentTransaction is not null || db.ChangeTracker.HasChanges() || db.ChangeTracker.Entries().Any())
            throw new InvalidOperationException("An empty context without an active transaction is required.");

        var companyKey = InternalIdentityKeyV1.Encode(company.Value); var idKey = InternalIdentityKeyV1.Encode(id.Value);
        var commitStarted = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var header = await db.Headers.SingleOrDefaultAsync(x => x.Company == companyKey && x.Id == idKey, ct);
            if (header is null) return new(SqlMaintenanceStatus.NotFound);
            var lines = await db.Lines.Where(x => x.OrderId == idKey).OrderBy(x => x.Position).ToArrayAsync(ct);
            var facts = await db.Facts.AsNoTracking().Where(x => x.OrderId == idKey).ToArrayAsync(ct);
            var current = CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(header, lines, facts));
            if (!string.Equals(current.Version.OpaqueValue, version.OpaqueValue, StringComparison.Ordinal)) return new(SqlMaintenanceStatus.Stale);
            if (current.Order.State != CustomerOrderState.Open) return new(SqlMaintenanceStatus.Rejected);
            var updated = await change(current.Order, ct);
            if (updated is null) return new(SqlMaintenanceStatus.Rejected);
            if (updated.State != CustomerOrderState.Open || updated.Company != company || updated.Id != id || updated.BusinessNumber != current.Order.BusinessNumber)
                throw new InvalidOperationException("Maintenance must preserve order identity, company, number and Open state.");
            if (!await validateReferences(tx.GetDbTransaction(), updated, ct)) return new(SqlMaintenanceStatus.InvalidReference);
            CustomerOrderWritePreparation.Stage(db, header, lines, facts, company, id, version, updated);
            await db.SaveChangesAsync(ct);
            commitStarted = true;
            await tx.CommitAsync(ct);
            return new(SqlMaintenanceStatus.Committed, updated);
        }
        catch (DbUpdateConcurrencyException) when (!commitStarted) { return new(SqlMaintenanceStatus.Stale); }
        // Cancellation during commit may arrive after SQL Server persisted the change.
        catch (OperationCanceledException) when (commitStarted) { return new(SqlMaintenanceStatus.UnknownOutcome); }
        catch (OperationCanceledException) { throw; }
        catch (Exception) when (!commitStarted) { return new(SqlMaintenanceStatus.TechnicalFailure); }
        catch (Exception) { return new(SqlMaintenanceStatus.UnknownOutcome); }
        finally { db.ChangeTracker.Clear(); }
    }
}
