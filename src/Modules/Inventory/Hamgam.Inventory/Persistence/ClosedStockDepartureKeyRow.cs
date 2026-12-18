using System;

namespace Hamgam.Inventory.Persistence;

internal sealed class ClosedStockDepartureKeyRow
{
    public byte[] Company { get; set; } = [];
    public byte[] KeyHash { get; set; } = [];
    public byte[] KeyBytes { get; set; } = [];
    public byte[] Fulfillment { get; set; } = [];
    public DateTimeOffset ClosedAt { get; set; }
}
