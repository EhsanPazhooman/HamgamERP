using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Product.Persistence;

internal sealed class ProductBundleRow
{
    public Guid Id { get; set; }
    public byte[] CompanyKey { get; set; } = [];
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool Active { get; set; }
    public byte[] Version { get; set; } = [];
    public List<ProductBundleComponentRow> Components { get; } = [];

    public BundleSummary ToSummary() => new(Id, Code, Name, Description, Active, Convert.ToBase64String(Version));
}

internal sealed class ProductBundleComponentRow
{
    public Guid BundleId { get; set; }
    public int Position { get; set; }
    public byte[] ProductId { get; set; } = [];
    public ProductRow Product { get; set; } = null!;
    public byte[] QuantityBits { get; set; } = [];

    public decimal Quantity => new(Enumerable.Range(0, 4).Select(i => BitConverter.ToInt32(QuantityBits, i * 4)).ToArray());
}

public sealed class EfProductBundleStore(ProductDbContext db) : IProductBundleStore
{
    private IQueryable<ProductBundleRow> ForCompany(CompanyId company)
    {
        var key = InternalIdentityKeyV1.Encode(company.Value);
        return db.Set<ProductBundleRow>().Where(x => x.CompanyKey == key);
    }

    public async Task<IReadOnlyList<BundleSummary>> SearchAsync(CompanyId company, bool activeOnly, string query, int offset, int limit, CancellationToken ct)
    {
        var rows = ForCompany(company).AsNoTracking();
        if (activeOnly) rows = rows.Where(x => x.Active);
        if (query.Length > 0) rows = rows.Where(x => x.Code.Contains(query) || x.Name.Contains(query));
        return (await rows.OrderBy(x => x.Code).Skip(offset).Take(limit).ToArrayAsync(ct)).Select(x => x.ToSummary()).ToArray();
    }

    public async Task<BundleDetail?> ReadAsync(CompanyId company, Guid id, bool activeOnly, CancellationToken ct, int? componentLimit = null)
    {
        var bundles = ForCompany(company).AsNoTracking().Where(x => x.Id == id && (!activeOnly || x.Active));
        var components = componentLimit is { } limit
            ? bundles.Include(x => x.Components.OrderBy(component => component.Position).Take(limit))
            : bundles.Include(x => x.Components);
        var row = await components.ThenInclude(x => x.Product).SingleOrDefaultAsync(ct);
        return row is null ? null : new(row.ToSummary(), row.Components.OrderBy(x => x.Position)
            .Select(x => (x.Product.ToDomain(), x.Quantity)).ToArray());
    }

    public async Task<BundleSummary?> ReadSummaryAsync(CompanyId company, Guid id, bool activeOnly, CancellationToken ct)
    {
        var row = await ForCompany(company).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && (!activeOnly || x.Active), ct);
        return row?.ToSummary();
    }

    public async Task<bool> IsActiveSnapshotAsync(CompanyId company, string code, string name, CancellationToken ct)
    {
        var row = await ForCompany(company).AsNoTracking().SingleOrDefaultAsync(x => x.Code == code && x.Active, ct);
        return row?.Code == code && row.Name == name;
    }

    public async Task<BundleWriteResult> SaveAsync(CompanyId company, Guid? id, string? expectedVersion, BundleDefinition definition, CancellationToken ct)
    {
        var code = definition.Code?.Trim();
        var name = definition.Name?.Trim();
        var description = definition.Description?.Trim();
        if (string.IsNullOrEmpty(code) || code.Length > BundleDefinition.CodeLimit ||
            string.IsNullOrEmpty(name) || name.Length > BundleDefinition.NameLimit ||
            description?.Length > BundleDefinition.DescriptionLimit || definition.Components is not { Count: > 0 } ||
            definition.Components.Any(x => x?.ProductId is null || x.Quantity <= 0))
            return new(BundleWriteCode.InvalidInput);

        var row = id is null ? null : await ForCompany(company).Include(x => x.Components).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (id is not null && row is null) return new(BundleWriteCode.NotFound);
        if (row is not null && row.ToSummary().Version != expectedVersion) return new(BundleWriteCode.StaleConflict);

        var products = new EfProductStore(db);
        foreach (var product in definition.Components.Select(x => x.ProductId).Distinct())
            if (!await products.ById(company, product).AnyAsync(ct)) return new(BundleWriteCode.InvalidInput);

        if (row is null)
        {
            row = new() { Id = Guid.NewGuid(), CompanyKey = InternalIdentityKeyV1.Encode(company.Value), Active = true };
            db.Add(row);
        }
        else
        {
            // Every edit advances the header version, including component-only edits.
            db.Entry(row).Property(x => x.Code).IsModified = true;
        }
        row.Code = code;
        row.Name = name;
        row.Description = string.IsNullOrEmpty(description) ? null : description;
        var old = row.Components.ToDictionary(x => x.Position);
        foreach (var (component, position) in definition.Components.Select((component, position) => (component, position)))
        {
            if (!old.Remove(position, out var item))
            {
                item = new() { BundleId = row.Id, Position = position };
                row.Components.Add(item);
            }
            item.ProductId = InternalIdentityKeyV1.Encode(component.ProductId.Value);
            item.QuantityBits = decimal.GetBits(component.Quantity).SelectMany(BitConverter.GetBytes).ToArray();
        }
        db.RemoveRange(old.Values);
        return await SaveChangesAsync(row.Id, ct);
    }

    public async Task<BundleWriteResult> DeactivateAsync(CompanyId company, Guid id, string expectedVersion, CancellationToken ct)
    {
        var row = await ForCompany(company).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return new(BundleWriteCode.NotFound);
        if (row.ToSummary().Version != expectedVersion) return new(BundleWriteCode.StaleConflict);
        row.Active = false;
        db.Entry(row).Property(x => x.Active).IsModified = true;
        return await SaveChangesAsync(id, ct);
    }

    private async Task<BundleWriteResult> SaveChangesAsync(Guid id, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); return new(BundleWriteCode.Success, id); }
        catch (DbUpdateConcurrencyException) { return new(BundleWriteCode.StaleConflict); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        { return new(BundleWriteCode.DuplicateCode); }
        finally { db.ChangeTracker.Clear(); }
    }
}
