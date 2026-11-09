using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Sales.Contracts;

// Authoritative owner reads: scope before lookup, ordering and limit. Comparisons are ordinal.
public interface ICustomerOrderReader
{
    ValueTask<CustomerOrder?> FindByIdAsync(CompanyId company, CustomerOrderId id, CancellationToken ct);
    ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId company, CustomerOrderBusinessNumber number, CancellationToken ct);
    ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId company, CustomerOrderId? after, int limit, CancellationToken ct);
}
