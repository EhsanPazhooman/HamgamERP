using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Sales.Persistence;

public enum SqlMaintenanceStatus { Committed, NotFound, Stale, Rejected, InvalidReference, TechnicalFailure, UnknownOutcome }
public sealed record SqlMaintenanceResult(SqlMaintenanceStatus Status, CustomerOrder? Order = null, CustomerOrderVersion? Version = null);

// Unregistered candidate: reference validation must use the supplied transaction,
// including Party, Product and any required UoM facts. The caller must authorize
// Company and Actor independently. This class owns and commits its transaction.
public sealed class SqlCustomerOrderMaintenance(SalesOrderPersistenceContext db)
{
    // Replay, eligibility and result retention are supplied by approved owner
    // bindings and must use this transaction. This writer never chooses their policy.
    public async Task<SqlMaintenanceResult> AcceptAsync(CompanyId company, CustomerOrderId id, CustomerOrderVersion version,
        Func<DbTransaction,CancellationToken,Task<bool>> begin,
        Func<CustomerOrder,CancellationToken,Task<CustomerOrder?>> decide,
        Func<DbTransaction,CustomerOrder,CancellationToken,Task<bool>> validate,
        Func<DbTransaction,CustomerOrder,CustomerOrderVersion,CancellationToken,Task> complete,CancellationToken ct=default)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(version);
        ArgumentNullException.ThrowIfNull(begin); ArgumentNullException.ThrowIfNull(decide); ArgumentNullException.ThrowIfNull(validate); ArgumentNullException.ThrowIfNull(complete);
        if(string.IsNullOrWhiteSpace(version.OpaqueValue)) throw new ArgumentException("Version is required.",nameof(version));
        if(db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any()) throw new InvalidOperationException("An empty context without an active transaction is required.");
        var committing=false;
        try
        {
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); var sql=tx.GetDbTransaction();
            if(!await begin(sql,ct)) return new(SqlMaintenanceStatus.Rejected);
            var owner=InternalIdentityKeyV1.Encode(company.Value); var key=InternalIdentityKeyV1.Encode(id.Value);
            var header=await db.Headers.SingleOrDefaultAsync(x=>x.Company==owner && x.Id==key,ct);
            if(header is null) return new(SqlMaintenanceStatus.NotFound);
            var lines=await db.Lines.Where(x=>x.OrderId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var facts=await db.Facts.AsNoTracking().Where(x=>x.OrderId==key).ToArrayAsync(ct);
            var current=CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(header,lines,facts));
            if(!StringComparer.Ordinal.Equals(current.Version.OpaqueValue,version.OpaqueValue)) return new(SqlMaintenanceStatus.Stale);
            if(current.Order.State!=CustomerOrderState.Open) return new(SqlMaintenanceStatus.Rejected);
            var accepted=await decide(current.Order,ct); if(accepted is null) return new(SqlMaintenanceStatus.Rejected);
            if(accepted.Company!=company || accepted.Id!=id || accepted.State!=CustomerOrderState.Accepted || accepted.Acceptance is null ||
                accepted.Relationship!=current.Order.Relationship || accepted.BusinessNumber!=current.Order.BusinessNumber || !accepted.Lines.SequenceEqual(current.Order.Lines))
                throw new InvalidOperationException("Acceptance must preserve source material and record the decision.");
            if(!await validate(sql,accepted,ct)) return new(SqlMaintenanceStatus.InvalidReference);
            CustomerOrderWritePreparation.Stage(db,header,lines,facts,company,id,version,accepted);
            await db.SaveChangesAsync(ct);
            var savedHeader=await db.Headers.AsNoTracking().SingleAsync(x=>x.Company==owner && x.Id==key,ct);
            var savedLines=await db.Lines.AsNoTracking().Where(x=>x.OrderId==key).OrderBy(x=>x.Position).ToArrayAsync(ct);
            var savedFacts=await db.Facts.AsNoTracking().Where(x=>x.OrderId==key).ToArrayAsync(ct);
            var saved=CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(savedHeader,savedLines,savedFacts));
            if(saved.Order.Id!=accepted.Id || saved.Order.Company!=company || saved.Order.State!=CustomerOrderState.Accepted || saved.Order.Acceptance!=accepted.Acceptance ||
                saved.Order.BusinessNumber!=accepted.BusinessNumber || saved.Order.Relationship!=accepted.Relationship || !saved.Order.Lines.SequenceEqual(accepted.Lines) || string.IsNullOrWhiteSpace(saved.Version.OpaqueValue))
                throw new InvalidOperationException("Acceptance readback differs from the decision.");
            await complete(sql,saved.Order,saved.Version,ct);
            await db.SaveChangesAsync(ct);
            committing=true; await tx.CommitAsync(ct);
            return new(SqlMaintenanceStatus.Committed,saved.Order,saved.Version);
        }
        catch(DbUpdateConcurrencyException) when(!committing) { return new(SqlMaintenanceStatus.Stale); }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(Exception) { return new(committing?SqlMaintenanceStatus.UnknownOutcome:SqlMaintenanceStatus.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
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
