using System;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Sales.Persistence;

// Unregistered read adapter; its provider, collation and read consistency are not approved.
public sealed class G12CustomerMaterialSource(G12SalesReadContext context) : ICustomerOrderReadMaterialSource
{
    public async ValueTask<CustomerOrderReadMaterial?> FindAsync(CompanyId company, CustomerOrderId id, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(company); ArgumentNullException.ThrowIfNull(id); ct.ThrowIfCancellationRequested();
        var row = await context.Customers.AsNoTracking().Include(x=>x.Lines).AsSingleQuery().SingleOrDefaultAsync(x=>x.Company==company.Value && x.Id==id.Value,ct);
        if (row is null) return null;
        if (!StringComparer.Ordinal.Equals(row.Company,company.Value) || !StringComparer.Ordinal.Equals(row.Id,id.Value)) throw new InvalidOperationException("Owner lookup returned inconsistent identity.");
        return G12SalesReadMapper.Customer(row);
    }
}
