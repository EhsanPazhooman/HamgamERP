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
    public Warehouse(WarehouseId id, CompanyId company, string? displayName = null)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company);
        if (displayName?.Length > 200) throw new ArgumentException("Display name is too long.", nameof(displayName));
        Id = id; Company = company; DisplayName = displayName;
    }
    public WarehouseId Id { get; }
    public CompanyId Company { get; }
    public string? DisplayName { get; }
}
