using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Domain;

namespace Hamgam.Product.Contracts;

// Create must atomically reject any existing identity, including in another Company.
// List applies Company and exclusive ordinal 'after' before ordering and limit (1..101).
public interface IProductStore
{
    ValueTask<bool> TryCreateAsync(Domain.Product product, CancellationToken ct);
    ValueTask<Domain.Product?> FindAsync(CompanyId company, ProductId id, CancellationToken ct);
    ValueTask<IReadOnlyList<Domain.Product>> ListAsync(CompanyId company, ProductId? after, int limit, CancellationToken ct);
    ValueTask<IReadOnlyList<Domain.Product>> SearchByDisplayNameAsync(CompanyId company, string name, ProductId? after, int limit, CancellationToken ct)
        => throw new System.NotSupportedException("Product name search is unavailable.");
}
public interface IProductIdGenerator { ProductId NewId(); }
