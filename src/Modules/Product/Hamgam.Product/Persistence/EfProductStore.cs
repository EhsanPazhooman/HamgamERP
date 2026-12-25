using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Product.Persistence;

// Non-production candidate. Scope/authorization are established by the caller.
public sealed class EfProductStore(ProductDbContext db, IProductUomHistoryGuard? history = null) : IProductStore
{
    public IQueryable<ProductRow> ById(CompanyId company, ProductId id)
    {
        var c = InternalIdentityKeyV1.Encode(company.Value); var key = InternalIdentityKeyV1.Encode(id.Value);
        return db.Set<ProductRow>().AsNoTracking().Where(x => x.CompanyKey == c && x.Id == key);
    }
    public IQueryable<ProductRow> ListQuery(CompanyId company, ProductId? after, int limit)
    {
        if (limit is < 1 or > 101) throw new ArgumentOutOfRangeException(nameof(limit));
        var c = InternalIdentityKeyV1.Encode(company.Value);
        if (after is null)
            return db.Set<ProductRow>().FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [product].[Products] WHERE [CompanyKey] = {c} ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]").AsNoTracking();
        var key = InternalIdentityKeyV1.Encode(after.Value).AsSpan(2).ToArray(); var length = key.Length + 2;
        return db.Set<ProductRow>().FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [product].[Products] WHERE [CompanyKey] = {c} AND (SUBSTRING([Id], 3, 256) > {key} OR (SUBSTRING([Id], 3, 256) = {key} AND DATALENGTH([Id]) > {length})) ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]").AsNoTracking();
    }
    public async ValueTask<bool> TryCreateAsync(Domain.Product product, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(product);
        if (db.ChangeTracker.HasChanges()) throw new InvalidOperationException("Create requires a context with no pending changes.");
        var row = new ProductRow(product); db.Add(row);
        try { await db.SaveChangesAsync(ct); db.Entry(row).State = EntityState.Detached; return true; }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            db.Entry(row).State = EntityState.Detached;
            var key = InternalIdentityKeyV1.Encode(product.Id.Value);
            if (await db.Set<ProductRow>().AsNoTracking().AnyAsync(x => x.Id == key, ct)) return false;
            throw;
        }
        catch { db.Entry(row).State = EntityState.Detached; throw; }
    }
    public async ValueTask<Domain.Product?> UpdateSalesPriceAsync(CompanyId company, ProductId id, string expectedVersion, MonetaryAmount price, CancellationToken ct)
    {
        var row = await ById(company, id).SingleOrDefaultAsync(ct);
        if (row is null || row.Kind != ProductKind.Good || Convert.ToBase64String(row.Version) != expectedVersion) return null;
        db.Attach(row);
        row.SetSalesPrice(price);
        db.Entry(row).Property(x=>x.SalesUnitPriceBits).IsModified = true;
        try { await db.SaveChangesAsync(ct); return row.ToDomain(); }
        catch (DbUpdateConcurrencyException) { return null; }
        finally { db.Entry(row).State = EntityState.Detached; }
    }
    public async ValueTask<Domain.Product?> UpdateUomAsync(CompanyId company, ProductId id, string expectedVersion, UomId uom, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        var row = await ById(company, id).SingleOrDefaultAsync(ct);
        if (row is null || row.Kind != ProductKind.Good || Convert.ToBase64String(row.Version) != expectedVersion) return null;
        if (row.Uom == uom.Value) return row.ToDomain();
        // A legacy Good may be configured only consistently with recorded quantities.
        if (history is null || !await history.IsCompatibleAsync(tx.GetDbTransaction(), id, uom, row.Uom is not null, ct)) return null;
        db.Attach(row);
        row.SetUom(uom);
        try { await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); return row.ToDomain(); }
        catch (DbUpdateConcurrencyException) { return null; }
        finally { db.Entry(row).State = EntityState.Detached; }
    }
    public async ValueTask<Domain.Product?> FindAsync(CompanyId company, ProductId id, CancellationToken ct)
    {
        var row = await ById(company, id).SingleOrDefaultAsync(ct); return row?.ToDomain();
    }
    public async ValueTask<IReadOnlyList<Domain.Product>> ListAsync(CompanyId company, ProductId? after, int limit, CancellationToken ct)
    {
        var rows = await ListQuery(company, after, limit).ToListAsync(ct);
        return rows.Select(x => x.ToDomain()).ToArray();
    }
    public IQueryable<ProductRow> SearchQuery(CompanyId company, string name, ProductId? after, int limit)
    {
        if (limit is < 1 or > 101) throw new ArgumentOutOfRangeException(nameof(limit));
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new ArgumentException("Invalid display name search.", nameof(name));
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        var key = after is null ? Array.Empty<byte>() : InternalIdentityKeyV1.Encode(after.Value).AsSpan(2).ToArray();
        return db.Set<ProductRow>().FromSqlInterpolated($"""
            SELECT TOP ({limit}) p.* FROM [product].[Products] p
            CROSS APPLY (
                -- V1 keys have a two-byte length followed by big-endian UTF-16 code units.
                -- Swap each unit's bytes to decode the displayed identifier for SQL text search.
                SELECT STRING_AGG(decoded.[CodeUnit], N'') WITHIN GROUP (ORDER BY decoded.[Position]) AS [Code]
                FROM (
                    SELECT positions.n AS [Position],
                        CONVERT(nvarchar(1), SUBSTRING(p.[Id], 4 + 2 * positions.n, 1)
                            + SUBSTRING(p.[Id], 3 + 2 * positions.n, 1)) AS [CodeUnit]
                    FROM (VALUES (0),(16),(32),(48),(64),(80),(96),(112)) high(n)
                    CROSS JOIN (VALUES (0),(1),(2),(3),(4),(5),(6),(7),(8),(9),(10),(11),(12),(13),(14),(15)) low(n)
                    CROSS APPLY (VALUES (high.n + low.n)) positions(n)
                    WHERE positions.n < (DATALENGTH(p.[Id]) - 2) / 2
                ) decoded
            ) referenceCode
            WHERE [CompanyKey] = {companyKey}
              AND (CHARINDEX({name}, [DisplayName] COLLATE Latin1_General_100_CI_AS_SC) > 0
                OR CHARINDEX({name}, referenceCode.[Code] COLLATE Latin1_General_100_CI_AS_SC) > 0)
              AND ({key.Length} = 0 OR SUBSTRING([Id], 3, 256) > {key}
                OR (SUBSTRING([Id], 3, 256) = {key} AND DATALENGTH([Id]) > {key.Length + 2}))
            ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]
            """).AsNoTracking();
    }

    public async ValueTask<IReadOnlyList<Domain.Product>> SearchByDisplayNameAsync(CompanyId company, string name, ProductId? after, int limit, CancellationToken ct)
    {
        var rows = await SearchQuery(company, name, after, limit).ToListAsync(ct);
        return rows.Select(x => x.ToDomain()).ToArray();
    }
}
