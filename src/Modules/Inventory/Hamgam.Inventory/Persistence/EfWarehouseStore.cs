using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Inventory.Persistence;

// Non-production candidate. Scope/authorization are established by the caller.
public sealed class EfWarehouseStore(InventoryDbContext db) : IWarehouseStore
{
    public IQueryable<WarehouseRow> ById(CompanyId company, WarehouseId id)
    {
        var c = InternalIdentityKeyV1.Encode(company.Value); var key = InternalIdentityKeyV1.Encode(id.Value);
        return db.Set<WarehouseRow>().AsNoTracking().Where(x => x.CompanyKey == c && x.Id == key);
    }
    public IQueryable<WarehouseRow> ListQuery(CompanyId company, WarehouseId? after, int limit)
    {
        if (limit is < 1 or > 101) throw new ArgumentOutOfRangeException(nameof(limit));
        var c = InternalIdentityKeyV1.Encode(company.Value);
        if (after is null)
            return db.Set<WarehouseRow>().FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [inventory].[Warehouses] WHERE [CompanyKey] = {c} ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]").AsNoTracking();
        var key = InternalIdentityKeyV1.Encode(after.Value).AsSpan(2).ToArray(); var length = key.Length + 2;
        return db.Set<WarehouseRow>().FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [inventory].[Warehouses] WHERE [CompanyKey] = {c} AND (SUBSTRING([Id], 3, 256) > {key} OR (SUBSTRING([Id], 3, 256) = {key} AND DATALENGTH([Id]) > {length})) ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]").AsNoTracking();
    }
    public async ValueTask<bool> TryCreateAsync(Warehouse warehouse, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(warehouse);
        if (db.ChangeTracker.HasChanges()) throw new InvalidOperationException("Create requires a context with no pending changes.");
        var row = new WarehouseRow(warehouse); db.Add(row);
        try { await db.SaveChangesAsync(ct); return true; }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.Entry(row).State = EntityState.Detached;
            var key = InternalIdentityKeyV1.Encode(warehouse.Id.Value);
            if (await db.Set<WarehouseRow>().AsNoTracking().AnyAsync(x => x.Id == key, ct)) return false;
            throw;
        }
        catch { db.Entry(row).State = EntityState.Detached; throw; }
    }
    public async ValueTask<Warehouse?> FindAsync(CompanyId company, WarehouseId id, CancellationToken ct)
    {
        var row = await ById(company, id).SingleOrDefaultAsync(ct); return row?.ToDomain();
    }
    public async ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId company, WarehouseId? after, int limit, CancellationToken ct)
    {
        var rows = await ListQuery(company, after, limit).ToListAsync(ct);
        return rows.Select(x => x.ToDomain()).ToArray();
    }
    public async ValueTask<IReadOnlyList<Warehouse>> SearchByDisplayNameAsync(CompanyId company, string name, WarehouseId? after, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 101) throw new ArgumentOutOfRangeException(nameof(limit));
        var owner = InternalIdentityKeyV1.Encode(company.Value);
        var firstPage = after is null;
        var key = after is null ? Array.Empty<byte>() : InternalIdentityKeyV1.Encode(after.Value).AsSpan(2).ToArray();
        var length = key.Length + 2;
        var rows = await db.Set<WarehouseRow>().FromSqlInterpolated($"""
            SELECT TOP ({limit}) * FROM [inventory].[Warehouses]
            WHERE [CompanyKey] = {owner} AND CHARINDEX({name}, [DisplayName]) > 0
              AND ({firstPage} = 1 OR SUBSTRING([Id], 3, 256) > {key}
                OR (SUBSTRING([Id], 3, 256) = {key} AND DATALENGTH([Id]) > {length}))
            ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]
            """).AsNoTracking().ToListAsync(ct);
        return rows.Select(row => row.ToDomain()).ToArray();
    }
}
