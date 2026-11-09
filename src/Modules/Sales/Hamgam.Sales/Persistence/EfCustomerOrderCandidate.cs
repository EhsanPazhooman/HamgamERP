using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Sales.Persistence;

// Offline candidate; never register as a production store. No uniqueness-safe writes exist yet.
public sealed class EfCustomerOrderCandidate(SalesDbContext db) : ICustomerOrderStore, ICustomerOrderReader
{
    public IQueryable<CustomerOrderRow> ByIdQuery(CompanyId company, CustomerOrderId id)
    {
        var c = InternalIdentityKeyV1.Encode(company.Value); var key = InternalIdentityKeyV1.Encode(id.Value);
        return db.Set<CustomerOrderRow>().AsNoTracking().Where(x => x.CompanyKey == c && x.Id == key);
    }
    public IQueryable<CustomerOrderRow> ListQuery(CompanyId company, CustomerOrderId? after, int limit)
    {
        if (limit is < 1 or > 101) throw new ArgumentOutOfRangeException(nameof(limit));
        var c = InternalIdentityKeyV1.Encode(company.Value);
        if (after is null)
            return db.Set<CustomerOrderRow>().FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [sales].[CustomerOrders] WHERE [CompanyKey] = {c} ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]").AsNoTracking();
        var key = InternalIdentityKeyV1.Encode(after.Value).AsSpan(2).ToArray(); var length = key.Length + 2;
        return db.Set<CustomerOrderRow>().FromSqlInterpolated($"SELECT TOP ({limit}) * FROM [sales].[CustomerOrders] WHERE [CompanyKey] = {c} AND (SUBSTRING([Id], 3, 256) > {key} OR (SUBSTRING([Id], 3, 256) = {key} AND DATALENGTH([Id]) > {length})) ORDER BY SUBSTRING([Id], 3, 256), DATALENGTH([Id]), [Id]").AsNoTracking();
    }
    public ValueTask<CreateOrderStoreResult> TryCreateAsync(CustomerOrder order, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(order); ct.ThrowIfCancellationRequested();
        // No write is attempted; a known non-commit, not a duplicate or uncertain outcome.
        return ValueTask.FromResult(CreateOrderStoreResult.Failed);
    }
    public async ValueTask<CustomerOrder?> FindByIdAsync(CompanyId company, CustomerOrderId id, CancellationToken ct)
    {
        var row = await ByIdQuery(company, id).SingleOrDefaultAsync(ct); return row?.ToDomain();
    }
    public ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId company, CustomerOrderBusinessNumber number, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        throw new NotSupportedException("Exact unbounded Business Number lookup is decision blocked.");
    }
    public async ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId company, CustomerOrderId? after, int limit, CancellationToken ct)
    {
        var rows = await ListQuery(company, after, limit).ToListAsync(ct); return rows.Select(x => x.ToDomain()).ToArray();
    }
}
