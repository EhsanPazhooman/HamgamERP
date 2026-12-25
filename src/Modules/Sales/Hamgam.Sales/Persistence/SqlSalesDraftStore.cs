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

public enum SqlSalesDraftStatus { Success, NotFound, Stale, Rejected, InvalidReference, TechnicalFailure, UnknownOutcome, IdempotencyConflict }
public sealed record SqlSalesDraftResult(SqlSalesDraftStatus Status, SalesOrderDraft? Order = null, string? Version = null, bool Replayed = false);

// Both delegates must enlist in the supplied transaction. The issuer must atomically
// reserve a never-reused Sales Order number in Company scope; it is not a CO counter.
public interface ISalesDraftNumberIssuer
{
    Task<SalesDraftNumberAllocation> ReserveAsync(DbTransaction transaction, CompanyId company, CancellationToken ct);
}
public sealed record SalesDraftNumberAllocation(SalesOrderBusinessNumber Number, byte[] EqualityKeyHash);
public interface ISalesDraftReferenceValidator
{
    Task<bool> ValidateAsync(DbTransaction transaction, SalesOrderDraft order, CancellationToken ct);
    Task<MonetaryAmount?> ReadSalesPriceAsync(DbTransaction transaction, CompanyId company, CustomerOrderProductReference product, CancellationToken ct)
        => Task.FromResult<MonetaryAmount?>(null);
}

// Not registered: a trusted caller must authorize Company and Actor before entry.
public sealed class SqlSalesDraftStore(SalesOrderPersistenceContext db, ISalesDraftReferenceValidator validator)
{
    public async Task<SalesOrderId?> FindIdByNumberAsync(CompanyId company, SalesOrderBusinessNumber number, ISalesDraftNumberPolicy policy, CancellationToken ct)
    {
        var companyKey = Key(company.Value);
        var equalityKey = policy.EqualityKey(number);
        var hash = SHA256.HashData(equalityKey);
        var row = await db.DraftHeaders.AsNoTracking().Where(x => x.Company == companyKey && x.NumberKeyHash == hash)
            .Select(x => new { x.Id, x.Number }).SingleOrDefaultAsync(ct);
        return row is not null && policy.EqualityKey(new(row.Number)).AsSpan().SequenceEqual(equalityKey) ? new(Unkey(row.Id)) : null;
    }

    // Material commands reuse the same Party, Product and UoM owner validation
    // as Draft maintenance, under their existing Sales transaction.
    public Task<bool> ValidateReferencesAsync(DbTransaction transaction,SalesOrderDraft order,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(transaction); ArgumentNullException.ThrowIfNull(order);
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The active Sales serializable transaction is required.");
        return validator.ValidateAsync(transaction,order,ct);
    }
    public Task<MonetaryAmount?> ReadSalesPriceAsync(DbTransaction transaction, CompanyId company, CustomerOrderProductReference product, CancellationToken ct)
        => validator.ReadSalesPriceAsync(transaction, company, product, ct);

    public async Task<SqlSalesDraftResult> CreateDirectAsync(CompanyId company, SalesOrderId id,
        CustomerRelationshipReference relationship, System.Collections.Generic.IReadOnlyList<DerivedSalesOrderLine> lines, ISalesDraftNumberIssuer issuer, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(relationship); ArgumentNullException.ThrowIfNull(lines); ArgumentNullException.ThrowIfNull(issuer);
        EnsureClean(); var committing = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var sql = tx.GetDbTransaction();
            // Validate without reserving a number when the relationship is invalid.
            var provisional = SalesOrderDraft.CreateDirect(id, company, new("validation"), relationship);
            if (lines.Any(x => x is null || x.SourceLineId is not null) || lines.Select(x => x.Id).Distinct().Count() != lines.Count) return new(SqlSalesDraftStatus.InvalidReference);
            foreach (var line in lines)
            {
                if (line.Price is not null) return new(SqlSalesDraftStatus.InvalidReference);
                var price = await ReadSalesPriceAsync(sql, company, line.Product, ct);
                if (price is null) return new(SqlSalesDraftStatus.Rejected);
                provisional = provisional.PutDirectLine(line.Id, line.Product, line.Quantity, price);
            }
            if (!await validator.ValidateAsync(sql, provisional, ct)) return new(SqlSalesDraftStatus.InvalidReference);
            var allocation = await issuer.ReserveAsync(sql, company, ct);
            if (allocation?.Number is null || allocation.EqualityKeyHash is not { Length: 32 }) throw new InvalidOperationException("Invalid number allocation.");
            var number = allocation.Number;
            var order = SalesOrderDraft.Restore(id, company, number, null, relationship, provisional.Lines);
            var header = new SalesDraftHeader { Id = Key(id.Value), Company = Key(company.Value), Number = number.Value, NumberKeyHash = allocation.EqualityKeyHash.ToArray(),
                SourceKind = 0, Relationship = Key(relationship.Value), State = 0 };
            db.DraftHeaders.Add(header);
            var rows = order.Lines.Select((line, position) => Row(header.Id, line, position)).ToArray();
            db.DraftLines.AddRange(rows);
            await db.SaveChangesAsync(ct);
            var result = await ReadSavedAsync(company, id, ct);
            if (result.Order is null || result.Order.Source is not null || result.Order.Relationship != relationship ||
                result.Order.BusinessNumber != number || !result.Order.Lines.SequenceEqual(order.Lines)) throw new InvalidOperationException("Inconsistent Sales Order readback.");
            committing = true; await tx.CommitAsync(ct);
            return result;
        }
        catch (OperationCanceledException) when (!committing) { throw; }
        catch (Exception) { return new(committing ? SqlSalesDraftStatus.UnknownOutcome : SqlSalesDraftStatus.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
    }

    public async Task<SqlSalesDraftResult> FindAsync(CompanyId company, SalesOrderId id, CancellationToken ct = default)
    {
        EnsureClean();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var key = Key(id.Value); var companyKey = Key(company.Value);
        var header = await db.DraftHeaders.AsNoTracking().SingleOrDefaultAsync(x => x.Id == key && x.Company == companyKey, ct);
        if (header is null) return new(SqlSalesDraftStatus.NotFound);
        var lines = await db.DraftLines.AsNoTracking().Where(x => x.OrderId == key).OrderBy(x => x.Position).ToArrayAsync(ct);
        var result = await RestoreWithFactsAsync(header, lines, ct);
        await ValidateSourceAsync(result.Order!, ct);
        await tx.CommitAsync(ct); return result;
    }

    public async Task<SqlSalesDraftResult> MaintainAsync(CompanyId company, SalesOrderId id, string version,
        Func<SalesOrderDraft, SalesOrderDraft?> change, CancellationToken ct = default,
        Func<DbTransaction,CancellationToken,Task<SqlSalesDraftResult?>>? begin=null,
        Func<DbTransaction,SqlSalesDraftResult,CancellationToken,Task>? complete=null,
        Func<DbTransaction,SalesOrderDraft,CancellationToken,Task<SalesOrderDraft?>>? prepare=null)
    {
        ArgumentNullException.ThrowIfNull(change); ArgumentException.ThrowIfNullOrWhiteSpace(version); EnsureClean(); var committing = false;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if(begin is not null) { var prior=await begin(tx.GetDbTransaction(),ct); if(prior is not null) return prior; }
            var key = Key(id.Value); var companyKey = Key(company.Value);
            var header = await db.DraftHeaders.SingleOrDefaultAsync(x => x.Id == key && x.Company == companyKey, ct);
            if (header is null) return new(SqlSalesDraftStatus.NotFound);
            var lines = await db.DraftLines.Where(x => x.OrderId == key).OrderBy(x => x.Position).ToArrayAsync(ct);
            var current = await RestoreWithFactsAsync(header, lines, ct);
            await ValidateSourceAsync(current.Order!, ct);
            if (!StringComparer.Ordinal.Equals(current.Version, version)) return new(SqlSalesDraftStatus.Stale);
            if (current.Order!.Commitment is not null) return new(SqlSalesDraftStatus.Rejected);
            SalesOrderDraft? updated;
            try { updated=prepare is null ? change(current.Order!) : await prepare(tx.GetDbTransaction(),current.Order!,ct); }
            catch(ArgumentException) { return new(SqlSalesDraftStatus.InvalidReference); }
            catch(InvalidOperationException) { return new(SqlSalesDraftStatus.Rejected); }
            if (updated is null) return new(SqlSalesDraftStatus.Rejected);
            ValidateChange(current.Order!, updated);
            foreach (var line in updated.Lines)
            {
                var existing = current.Order.Lines.SingleOrDefault(x => x.Id == line.Id && x.Product == line.Product);
                if (existing is not null)
                {
                    if (existing.Price != line.Price) return new(SqlSalesDraftStatus.Rejected);
                }
                else if (line.Price is null || await ReadSalesPriceAsync(tx.GetDbTransaction(),company,line.Product,ct) != line.Price)
                    return new(SqlSalesDraftStatus.Rejected);
            }
            if (!await validator.ValidateAsync(tx.GetDbTransaction(), updated, ct)) return new(SqlSalesDraftStatus.InvalidReference);
            header.Relationship = Key(updated.Relationship.Value);
            db.Entry(header).Property(x => x.Relationship).IsModified = true;
            var old = lines.ToDictionary(x => Convert.ToBase64String(x.LineId), StringComparer.Ordinal);
            var next = updated.Lines.Select((line, position) => Row(key, line, position)).ToArray();
            var retained = next.Select(x => Convert.ToBase64String(x.LineId)).ToHashSet(StringComparer.Ordinal);
            foreach (var row in lines.Where(x => !retained.Contains(Convert.ToBase64String(x.LineId)))) db.DraftLines.Remove(row);
            foreach (var row in next)
            {
                if (!old.TryGetValue(Convert.ToBase64String(row.LineId), out var existing)) { db.DraftLines.Add(row); continue; }
                existing.Position = row.Position; existing.Product = row.Product; existing.Uom = row.Uom;
                existing.QuantityBits = row.QuantityBits; existing.PriceBits = row.PriceBits; existing.Currency = row.Currency;
            }
            await db.SaveChangesAsync(ct);
            var result = await ReadSavedAsync(company, id, ct);
            if (result.Order is null || result.Order.Id != updated.Id || result.Order.Company != updated.Company ||
                result.Order.BusinessNumber != updated.BusinessNumber || result.Order.Source != updated.Source ||
                result.Order.Relationship != updated.Relationship || !result.Order.Lines.SequenceEqual(updated.Lines))
                throw new InvalidOperationException("Inconsistent Sales Order readback.");
            if(complete is not null) { await complete(tx.GetDbTransaction(),result,ct); await db.SaveChangesAsync(ct); }
            committing = true; await tx.CommitAsync(ct); return result;
        }
        catch (DbUpdateConcurrencyException) when (!committing) { return new(SqlSalesDraftStatus.Stale); }
        catch (OperationCanceledException) when (!committing) { throw; }
        catch (Exception) { return new(committing ? SqlSalesDraftStatus.UnknownOutcome : SqlSalesDraftStatus.TechnicalFailure); }
        finally { db.ChangeTracker.Clear(); }
    }

    private void EnsureClean()
    {
        if (db.Database.CurrentTransaction is not null || db.ChangeTracker.Entries().Any())
            throw new InvalidOperationException("An empty context without a transaction is required.");
    }
    internal async Task<SqlSalesDraftResult> ReadSavedAsync(CompanyId company, SalesOrderId id, CancellationToken ct)
    {
        var key = Key(id.Value); var companyKey = Key(company.Value);
        var header = await db.DraftHeaders.AsNoTracking().SingleAsync(x => x.Id == key && x.Company == companyKey, ct);
        var rows = await db.DraftLines.AsNoTracking().Where(x => x.OrderId == key).OrderBy(x => x.Position).ToArrayAsync(ct);
        var result = await RestoreWithFactsAsync(header, rows, ct);
        await ValidateSourceAsync(result.Order!, ct);
        return result;
    }
    internal async Task<SqlSalesDraftResult> RestoreWithFactsAsync(SalesDraftHeader header, SalesDraftLine[] rows, CancellationToken ct)
    {
        var fact = await db.Commitments.AsNoTracking().SingleOrDefaultAsync(x => x.OrderId == header.Id, ct);
        var facts = await db.CommitmentLines.AsNoTracking().Where(x => x.OrderId == header.Id).ToArrayAsync(ct);
        var finalization=header.State is 2 or 3 ? await db.Finalizations.AsNoTracking().SingleOrDefaultAsync(x=>x.OrderId==header.Id,ct) : null;
        return Restore(header, rows, fact, facts,finalization);
    }
    internal async Task ValidateSourceAsync(SalesOrderDraft order, CancellationToken ct)
    {
        if (order.Source is null) return;
        var sourceId = Key(order.Source.Value); var company = Key(order.Company.Value);
        var sourceHeader = await db.Headers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == sourceId && x.Company == company, ct);
        if (sourceHeader is null) throw new InvalidOperationException("Derived source is unavailable.");
        var sourceLines = await db.Lines.AsNoTracking().Where(x => x.OrderId == sourceId).OrderBy(x => x.Position).ToArrayAsync(ct);
        var facts = await db.Facts.AsNoTracking().Where(x => x.OrderId == sourceId).ToArrayAsync(ct);
        var source = CustomerOrderReadMaterialMapper.Restore(SqlCustomerOrderReader.RestoreMaterial(sourceHeader, sourceLines, facts)).Order;
        if (source.State != CustomerOrderState.Accepted || source.Relationship != order.Relationship || source.Lines.Count != order.Lines.Count || (source.Pricing is not null && (order.Discount != source.Pricing.Discount || order.Lines.Any(l => l.SourceLineId is null || l.Price != source.Pricing.Price(l.SourceLineId)))) ||
            order.Lines.Any(line => !source.Lines.Any(original => original.Id == line.SourceLineId && original.Product == line.Product && original.Quantity == line.Quantity)))
            throw new InvalidOperationException("Derived Sales Order provenance does not match its accepted source.");
    }
    private static void ValidateChange(SalesOrderDraft before, SalesOrderDraft after)
    {
        if (before.Id != after.Id || before.Company != after.Company || before.BusinessNumber != after.BusinessNumber ||
            before.Source != after.Source || before.Discount != after.Discount || after.Commitment is not null ||
            (before.Source is not null && (before.Relationship != after.Relationship || before.Lines.Count != after.Lines.Count ||
                before.Lines.Where((line, i) => line.Id != after.Lines[i].Id || line.SourceLineId != after.Lines[i].SourceLineId || line.Product != after.Lines[i].Product || line.Quantity != after.Lines[i].Quantity).Any())))
            throw new InvalidOperationException("Invalid Draft mutation.");
    }
    internal static SqlSalesDraftResult Restore(SalesDraftHeader h, SalesDraftLine[] rows, SalesCommitmentRow? fact = null, SalesCommitmentLineRow[]? facts = null,SalesFinalizationRow? finalization=null)
    {
        facts ??= [];
        if (h.Version is not { Length: 8 } || h.NumberKeyHash is not { Length: 32 } || h.State is not (0 or 1 or 2 or 3) || h.SourceKind is not (0 or 1) || (h.SourceKind == 0) != (h.SourceOrder is null) ||
            rows.Where((r, i) => r.Position != i || !r.OrderId.SequenceEqual(h.Id)).Any()) throw new InvalidOperationException("Invalid persisted Sales Order.");
        var lines = rows.Select(r => new DerivedSalesOrderLine(new(Unkey(r.LineId)), r.SourceLine is null ? null : new(Unkey(r.SourceLine)),
            new(Unkey(r.Product)), new(Decimal(r.QuantityBits), new(Unkey(r.Uom))),
            r.PriceBits is null && r.Currency is null ? null : r.PriceBits is not null && r.Currency is not null ? new(Decimal(r.PriceBits), new(r.Currency)) : throw new InvalidOperationException("Invalid price."))).ToArray();
        if ((h.State == 0 && (fact is not null || facts.Length != 0)) || (h.State is 1 or 2 or 3 && (fact is null || !fact.OrderId.SequenceEqual(h.Id))) || facts.Any(x => !x.OrderId.SequenceEqual(h.Id)) ||
            (h.State is 2 or 3 ? finalization is null || finalization.State!=h.State || !finalization.OrderId.SequenceEqual(h.Id) || !finalization.Company.SequenceEqual(h.Company) || !finalization.ResultVersion.SequenceEqual(h.Version) : finalization is not null))
            throw new InvalidOperationException("Invalid commitment ownership.");
        var history = fact is null ? null : facts.OrderBy(x => Array.FindIndex(rows, row => row.LineId.SequenceEqual(x.LineId))).Select(x => new CommittedSalesLine(new(Unkey(x.LineId)), x.SourceLine is null ? null : new(Unkey(x.SourceLine)),
            new(Unkey(x.Product)), new(Decimal(x.QuantityBits), new(Unkey(x.Uom))), new(Decimal(x.PriceBits), new(x.Currency)), (CommittedProductKind)x.ProductKind)).ToArray();
        var order = SalesOrderDraft.Restore(new(Unkey(h.Id)), new(Unkey(h.Company)), new(h.Number), h.SourceOrder is null ? null : new(Unkey(h.SourceOrder)), new(Unkey(h.Relationship)), lines,
            fact is null ? null : new(Unkey(fact.Actor)), fact?.At, fact is null ? null : new((CommittedPartyKind)fact.PartyKind, Unkey(fact.PartyId)), history,
            finalization is null?null:new((SalesFinalState)finalization.State,new(Unkey(finalization.Actor)),finalization.At,finalization.Reason),h.DiscountBits is null?null:Decimal(h.DiscountBits),fact?.DiscountBits is null?null:Decimal(fact.DiscountBits));
        return new(SqlSalesDraftStatus.Success, order, Convert.ToBase64String(h.Version));
    }
    internal static SalesDraftLine Row(byte[] id, DerivedSalesOrderLine line, int position) => new() { OrderId = id, LineId = Key(line.Id.Value), Position = position,
        SourceLine = line.SourceLineId is null ? null : Key(line.SourceLineId.Value), Product = Key(line.Product.Value), Uom = Key(line.Quantity.Uom.Value), QuantityBits = Bytes(line.Quantity.Amount),
        PriceBits = line.Price is null ? null : Bytes(line.Price.Amount), Currency = line.Price?.Currency.Value };
    private static byte[] Key(string value) => InternalIdentityKeyV1.Encode(value);
    private static string Unkey(byte[] value) => InternalIdentityKeyV1.Decode(value);
    internal static byte[] Bytes(decimal value) { using var s = new MemoryStream(); using var w = new BinaryWriter(s); foreach (var v in decimal.GetBits(value)) w.Write(v); return s.ToArray(); }
    private static decimal Decimal(byte[] value) { if (value.Length != 16) throw new InvalidOperationException("Invalid decimal."); using var r = new BinaryReader(new MemoryStream(value)); return new([r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32()]); }
}
