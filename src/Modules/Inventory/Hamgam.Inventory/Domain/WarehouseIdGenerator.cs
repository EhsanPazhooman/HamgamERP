using System;
using Hamgam.Inventory.Contracts;

namespace Hamgam.Inventory.Domain;

// Random technical identity; collision is still arbitrated by the store.
public sealed class WarehouseIdGenerator : IWarehouseIdGenerator
{
    public WarehouseId NewId() => new(Guid.NewGuid().ToString("N"));
}
