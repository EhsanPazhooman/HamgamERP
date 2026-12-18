namespace Hamgam.Fulfillment.Persistence;

internal sealed class ClosedFulfillmentCreateKeyRow
{
    public byte[] Company { get; set; } = [];
    public byte[] KeyHash { get; set; } = [];
    public byte[] KeyBytes { get; set; } = [];
    public byte[] SalesOrderId { get; set; } = [];
    public System.DateTimeOffset ClosedAt { get; set; }
}
