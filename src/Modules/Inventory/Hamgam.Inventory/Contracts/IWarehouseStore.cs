using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Domain;

namespace Hamgam.Inventory.Contracts;

// Atomic identity uniqueness; Company and exclusive ordinal 'after' precede the bounded window (1..101).
public interface IWarehouseStore
{
    ValueTask<bool> TryCreateAsync(Warehouse warehouse, CancellationToken ct);
    ValueTask<Warehouse?> FindAsync(CompanyId company, WarehouseId id, CancellationToken ct);
    ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId company, WarehouseId? after, int limit, CancellationToken ct);
    ValueTask<IReadOnlyList<Warehouse>> SearchByDisplayNameAsync(CompanyId company, string name, WarehouseId? after, int limit, CancellationToken ct)
        => throw new System.NotSupportedException("Warehouse name search is unavailable.");
}
public interface IWarehouseIdGenerator { WarehouseId NewId(); }
