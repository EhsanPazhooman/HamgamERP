using System;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Sales;

// Not registered: durable version, provider, collation and snapshot consistency remain unverified.
public sealed class G12SalesOrderStoreReader(G12SalesReadContext context) : ISalesOrderReader
{
    public async ValueTask<VersionedSalesOrder?> FindAsync(CompanyId company, SalesOrderId id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(id); ct.ThrowIfCancellationRequested();
        var row = await context.Orders.AsNoTracking().Include(x=>x.Lines).AsSingleQuery().SingleOrDefaultAsync(x=>x.Company==company.Value && x.Id==id.Value,ct);
        if (row is null) return null;
        if (!StringComparer.Ordinal.Equals(row.Company,company.Value) || !StringComparer.Ordinal.Equals(row.Id,id.Value)) throw new InvalidOperationException("Owner lookup returned inconsistent identity.");
        var restored = G12SalesReadMapper.Sales(row); return new(restored.Order,new(restored.Version));
    }
}
