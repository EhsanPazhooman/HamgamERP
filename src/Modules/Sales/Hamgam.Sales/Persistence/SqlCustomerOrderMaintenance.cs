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
public sealed record SqlMaintenanceResult(SqlMaintenanceStatus Status, CustomerOrder? Order = null);

// Unregistered candidate: reference validation must use the supplied transaction,
// including Party, Product and any required UoM facts. The caller must authorize
// Company and Actor independently. This class owns and commits its transaction.
public sealed class SqlCustomerOrderMaintenance(SalesOrderPersistenceContext db)
{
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
