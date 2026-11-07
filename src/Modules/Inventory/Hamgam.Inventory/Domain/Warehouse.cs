using System;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Inventory.Domain;

public sealed record WarehouseId
{
    public WarehouseId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed class Warehouse
{
    public Warehouse(WarehouseId id, CompanyId company)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company);
        Id = id; Company = company;
    }
    public WarehouseId Id { get; }
    public CompanyId Company { get; }
}
