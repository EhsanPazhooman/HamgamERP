using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Sales.Persistence;

// Company-scoped reads use one serializable transaction for header, lines and facts.
public sealed class SqlCustomerOrderReader(SalesOrderPersistenceContext db) : ICustomerOrderReader, ICustomerOrderReadMaterialSource
{
    public async ValueTask<CustomerOrder?> FindByIdAsync(CompanyId company, CustomerOrderId id, CancellationToken ct)
        => (await FindAsync(company, id, ct)) is { } material ? CustomerOrderReadMaterialMapper.Restore(material).Order : null;

    public async ValueTask<CustomerOrderReadMaterial?> FindAsync(CompanyId company, CustomerOrderId id, CancellationToken ct)
    {
        var companyKey = InternalIdentityKeyV1.Encode(company.Value); var idKey = InternalIdentityKeyV1.Encode(id.Value);
        await using var tx = await BeginReadAsync(ct);
        var header = await db.Headers.AsNoTracking().SingleOrDefaultAsync(x => x.Company == companyKey && x.Id == idKey, ct);
        var result = header is null ? null : await MaterialAsync(header, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return result;
    }

    public async ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId company, CustomerOrderBusinessNumber number, CancellationToken ct)
    {
        if (!CustomerOrderNumberPolicy.TryParseLookup(number.Value, out var sequence)) return null;
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        await using var tx = await BeginReadAsync(ct);
        var header = await db.Headers.AsNoTracking().SingleOrDefaultAsync(x => x.Company == companyKey && x.NumberSequence == sequence, ct);
        var material = header is null ? null : await MaterialAsync(header, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return material is null ? null : CustomerOrderReadMaterialMapper.Restore(material).Order;
    }

    public async ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId company, CustomerOrderId? after, int limit, CancellationToken ct)
    {
        if (limit is < 1 or > 101) throw new ArgumentOutOfRangeException(nameof(limit));
        var companyKey = InternalIdentityKeyV1.Encode(company.Value);
        await using var tx = await BeginReadAsync(ct);
        var query = after is null
            ? db.Headers.FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [sales].[CustomerOrders] WHERE [Company] = {companyKey} ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]")
            : PageAfter(companyKey, InternalIdentityKeyV1.Encode(after.Value), limit);
        var headers = await query.AsNoTracking().ToArrayAsync(ct);
        var result = new List<CustomerOrder>(headers.Length);
        foreach (var header in headers) result.Add(CustomerOrderReadMaterialMapper.Restore(await MaterialAsync(header, ct)).Order);
        if (tx is not null) await tx.CommitAsync(ct);
        return result;
    }

    private async Task<IDbContextTransaction?> BeginReadAsync(CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not { } current)
            return await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var transaction = current.GetDbTransaction();
        if (transaction.Connection != db.Database.GetDbConnection() || transaction.Connection.State != ConnectionState.Open || transaction.IsolationLevel != IsolationLevel.Serializable)
            throw new InvalidOperationException("An open serializable transaction on the Sales connection is required.");
        return null;
    }

    private IQueryable<SalesOrderHeader> PageAfter(byte[] company, byte[] encoded, int limit)
    {
        var key = encoded.AsSpan(2).ToArray(); var length = encoded.Length;
        return db.Headers.FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [sales].[CustomerOrders] WHERE [Company] = {company} AND (SUBSTRING([Id], 3, 256) > {key} OR (SUBSTRING([Id], 3, 256) = {key} AND DATALENGTH([Id]) > {length})) ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]");
    }

    private async Task<CustomerOrderReadMaterial> MaterialAsync(SalesOrderHeader header, CancellationToken ct)
    {
        var lines = await db.Lines.AsNoTracking().Where(x => x.OrderId == header.Id).OrderBy(x => x.Position).ToArrayAsync(ct);
        var facts = await db.Facts.AsNoTracking().Where(x => x.OrderId == header.Id).ToArrayAsync(ct);
        return RestoreMaterial(header, lines, facts);
    }

    internal static CustomerOrderReadMaterial RestoreMaterial(SalesOrderHeader header, SalesOrderLine[] lines, SalesOrderFact[] facts)
    {
        if (header.Version is not { Length: 8 } || header.NumberSequence < 1 || facts.Length > 1) throw new InvalidOperationException("Invalid stored order metadata.");
        var previousPosition = -1;
        var restoredLines = lines.Select(row =>
        {
            if (row.Position < 0 || row.Position <= previousPosition || !row.OrderId.SequenceEqual(header.Id) || row.QuantityBits.Length != 16) throw new InvalidOperationException("Invalid order line.");
            previousPosition = row.Position;
            using var reader = new BinaryReader(new MemoryStream(row.QuantityBits));
            var amount = new decimal(new[] { reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32() });
            return new CustomerOrderLine(new(InternalIdentityKeyV1.Decode(row.LineId)), new(InternalIdentityKeyV1.Decode(row.Product)),
                new Quantity(amount, new UomId(InternalIdentityKeyV1.Decode(row.Uom))), row.ReadBundle());
        }).ToArray();
        CustomerOrderAcceptance? acceptance = null; CustomerOrderRejection? rejection = null;
        if (facts.Length == 1)
        {
            var fact = facts[0];
            if (!fact.OrderId.SequenceEqual(header.Id)) throw new InvalidOperationException("Invalid fact ownership.");
            var actor = new ActorId(InternalIdentityKeyV1.Decode(fact.Actor));
            if (fact.State == (int)CustomerOrderState.Accepted && fact.Reason is null) acceptance = new(actor, fact.At);
            else if (fact.State == (int)CustomerOrderState.Rejected) rejection = new(actor, fact.At, fact.Reason);
            else throw new InvalidOperationException("Invalid recorded decision.");
        }
        var material = new CustomerOrderReadMaterial(new(InternalIdentityKeyV1.Decode(header.Id)), new(InternalIdentityKeyV1.Decode(header.Company)),
            new(InternalIdentityKeyV1.Decode(header.Relationship)), new(CustomerOrderNumberPolicy.Format(header.NumberSequence)), restoredLines,
            (CustomerOrderState)header.State, acceptance, rejection, new(Convert.ToBase64String(header.Version)), header.Notes, header.AcceptedPricing is null ? null : AcceptancePricing.Decode(header.AcceptedPricing));
        _ = CustomerOrderReadMaterialMapper.Restore(material);
        return material;
    }
}
