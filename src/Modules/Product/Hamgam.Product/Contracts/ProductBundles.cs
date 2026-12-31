using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Domain;

namespace Hamgam.Product.Contracts;

public sealed record BundleComponent(ProductId ProductId, decimal Quantity);
public sealed record BundleDefinition(string Code, string Name, string? Description, IReadOnlyList<BundleComponent> Components)
{
    public const int CodeLimit = 100;
    public const int NameLimit = 200;
    public const int DescriptionLimit = 2000;
}
public sealed record BundleSummary(Guid Id, string Code, string Name, string? Description, bool Active, string Version);
public sealed record BundleDetail(BundleSummary Bundle, IReadOnlyList<(Domain.Product Product, decimal Quantity)> Components)
{
    public decimal? CurrentValue()
    {
        try
        {
            decimal total = 0;
            foreach (var (product, quantity) in Components)
            {
                if (product.SalesUnitPrice is not { } price) return null;
                total += price.Amount * quantity;
            }
            return total;
        }
        catch (OverflowException) { return null; }
    }
}
public enum BundleWriteCode { Success, InvalidInput, NotFound, DuplicateCode, StaleConflict }
public sealed record BundleWriteResult(BundleWriteCode Code, Guid? Id = null);

public interface IProductBundleStore
{
    Task<IReadOnlyList<BundleSummary>> SearchAsync(CompanyId company, bool activeOnly, string query, int offset, int limit, CancellationToken ct);
    Task<BundleDetail?> ReadAsync(CompanyId company, Guid id, bool activeOnly, CancellationToken ct, int? componentLimit = null);
    Task<BundleSummary?> ReadSummaryAsync(CompanyId company, Guid id, bool activeOnly, CancellationToken ct);
    Task<bool> IsActiveSnapshotAsync(CompanyId company, string code, string name, CancellationToken ct);
    Task<BundleWriteResult> SaveAsync(CompanyId company, Guid? id, string? expectedVersion, BundleDefinition definition, CancellationToken ct);
    Task<BundleWriteResult> DeactivateAsync(CompanyId company, Guid id, string expectedVersion, CancellationToken ct);
}
