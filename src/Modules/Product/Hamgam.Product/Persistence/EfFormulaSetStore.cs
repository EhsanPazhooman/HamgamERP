using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Product.Persistence;

internal sealed class FormulaSetRow
{
    public Guid Id { get; set; }
    public byte[] CompanyKey { get; set; } = [];
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool Active { get; set; }
    public string DefinitionJson { get; set; } = "";
    public byte[] Version { get; set; } = [];

    public FormulaSetSummary ToSummary() => new(Id, Code, Name, Description, Active, Convert.ToBase64String(Version));
}

public sealed class EfFormulaSetStore(ProductDbContext db) : IFormulaSetStore
{
    private IQueryable<FormulaSetRow> ForCompany(CompanyId company)
    {
        var key = InternalIdentityKeyV1.Encode(company.Value);
        return db.Set<FormulaSetRow>().Where(x => x.CompanyKey == key);
    }

    public async Task<IReadOnlyList<FormulaSetSummary>> SearchAsync(CompanyId company, string query, int offset, int limit, CancellationToken ct,
        bool activeOnly = false)
    {
        var rows = ForCompany(company).AsNoTracking();
        if (activeOnly) rows = rows.Where(x => x.Active);
        if (query.Length > 0) rows = rows.Where(x => x.Code.Contains(query) || x.Name.Contains(query));
        var headers = await rows.OrderBy(x => x.Code).Skip(offset).Take(limit)
            .Select(x => new { x.Id, x.Code, x.Name, x.Description, x.Active, x.Version }).ToArrayAsync(ct);
        return headers.Select(x => new FormulaSetSummary(x.Id, x.Code, x.Name, x.Description, x.Active, Convert.ToBase64String(x.Version))).ToArray();
    }

    public async Task<FormulaSetDetail?> ReadAsync(CompanyId company, Guid id, CancellationToken ct)
    {
        var row = await ForCompany(company).AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        return row is null ? null : new(row.ToSummary(), JsonSerializer.Deserialize<FormulaProgram>(row.DefinitionJson)!);
    }

    public async Task<FormulaWriteResult> SaveAsync(CompanyId company, Guid? id, string? version, FormulaSetDefinition definition, CancellationToken ct)
    {
        var row = id is null ? null : await ForCompany(company).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (id is not null && row is null) return new(FormulaWriteCode.NotFound);
        if (row is not null && row.ToSummary().Version != version) return new(FormulaWriteCode.StaleConflict);
        if (row is null)
        {
            row = new() { Id = Guid.NewGuid(), CompanyKey = InternalIdentityKeyV1.Encode(company.Value), Active = true };
            db.Add(row);
        }
        else
        {
            // Even a definition-only edit must check and advance the row version.
            db.Entry(row).Property(x => x.DefinitionJson).IsModified = true;
        }
        row.Code = definition.Code;
        row.Name = definition.Name;
        row.Description = definition.Description;
        row.DefinitionJson = JsonSerializer.Serialize(definition.Program);
        return await SaveChangesAsync(row.Id, ct);
    }

    public async Task<FormulaWriteResult> DeactivateAsync(CompanyId company, Guid id, string version, CancellationToken ct)
    {
        var row = await ForCompany(company).SingleOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return new(FormulaWriteCode.NotFound);
        if (row.ToSummary().Version != version) return new(FormulaWriteCode.StaleConflict);
        row.Active = false;
        db.Entry(row).Property(x => x.Active).IsModified = true;
        return await SaveChangesAsync(id, ct);
    }

    private async Task<FormulaWriteResult> SaveChangesAsync(Guid id, CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); return new(FormulaWriteCode.Success, id); }
        catch (DbUpdateConcurrencyException) { return new(FormulaWriteCode.StaleConflict); }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        { return new(FormulaWriteCode.DuplicateCode); }
        finally { db.ChangeTracker.Clear(); }
    }
}
