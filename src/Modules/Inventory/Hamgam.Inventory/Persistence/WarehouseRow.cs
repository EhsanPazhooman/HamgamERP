using System;
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Domain;

namespace Hamgam.Inventory.Persistence;

public sealed class WarehouseRow
{
    private byte[] _id = null!;
    private byte[] _companyKey = null!;
    private WarehouseRow() { }
    public WarehouseRow(Warehouse warehouse)
    {
        ArgumentNullException.ThrowIfNull(warehouse);
        _id = InternalIdentityKeyV1.Encode(warehouse.Id.Value);
        _companyKey = InternalIdentityKeyV1.Encode(warehouse.Company.Value);
        DisplayName = warehouse.DisplayName;
    }
    public byte[] Id => (byte[])_id.Clone();
    public byte[] CompanyKey => (byte[])_companyKey.Clone();
    public string? DisplayName { get; private set; }
    public Warehouse ToDomain() => new(new WarehouseId(InternalIdentityKeyV1.Decode(_id)), new CompanyId(InternalIdentityKeyV1.Decode(_companyKey)), DisplayName);
}
