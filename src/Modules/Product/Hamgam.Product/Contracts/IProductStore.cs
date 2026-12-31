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
    ValueTask<Domain.Product?> UpdateCodeAsync(CompanyId company, ProductId id, string expectedVersion, string code, CancellationToken ct)
        => throw new System.NotSupportedException("Product code maintenance is unavailable.");
    ValueTask<Domain.Product?> UpdateDetailsAsync(CompanyId company, ProductId id, string expectedVersion, string displayName, string code, CancellationToken ct)
        => throw new System.NotSupportedException("Product details maintenance is unavailable.");
    ValueTask<Domain.Product?> UpdateSalesPriceAsync(CompanyId company, ProductId id, string expectedVersion, MonetaryAmount price, CancellationToken ct)
        => throw new System.NotSupportedException("Product price maintenance is unavailable.");
    ValueTask<Domain.Product?> UpdateUomAsync(CompanyId company, ProductId id, string expectedVersion, UomId uom, CancellationToken ct)
        => throw new System.NotSupportedException("Product unit maintenance is unavailable.");
    ValueTask<Domain.Product?> FindAsync(CompanyId company, ProductId id, CancellationToken ct);
    ValueTask<IReadOnlyList<Domain.Product>> ListAsync(CompanyId company, ProductId? after, int limit, CancellationToken ct);
    ValueTask<IReadOnlyList<Domain.Product>> SearchAsync(CompanyId company, string query, ProductId? after, int limit, CancellationToken ct)
        => throw new System.NotSupportedException("Product name and code search is unavailable.");
}
// The host supplies a transaction-bound check of the Sales and Inventory owner records.
public interface IProductUomHistoryGuard
{
    Task<bool> IsCompatibleAsync(System.Data.Common.DbTransaction transaction, ProductId product, UomId unit, bool changing, CancellationToken ct);
}
public interface IProductIdGenerator { ProductId NewId(); }
