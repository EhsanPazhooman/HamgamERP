using System;

namespace Hamgam.Fulfillment.Persistence;

internal sealed class ClosedDeliveryKeyRow
{
    public byte[] Company { get; set; } = [];
    public byte[] KeyHash { get; set; } = [];
    public byte[] KeyBytes { get; set; } = [];
    public byte[] FulfillmentId { get; set; } = [];
    public DateTimeOffset ClosedAt { get; set; }
}
