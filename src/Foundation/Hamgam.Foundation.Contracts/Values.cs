using System;

namespace Hamgam.Foundation.Contracts;

// Opaque, ordinal identifiers; validity of the referenced entity is a separate concern.
public sealed record CompanyId
{
    public CompanyId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public sealed record ActorId
{
    public ActorId(string value) { ArgumentException.ThrowIfNullOrWhiteSpace(value); Value = value; }
    public string Value { get; }
}
public sealed record CurrencyId
{
    public CurrencyId(string value) { ArgumentException.ThrowIfNullOrWhiteSpace(value); Value = value; }
    public string Value { get; }
}
public sealed record UomId
{
    public UomId(string value) { ArgumentException.ThrowIfNullOrWhiteSpace(value); Value = value; }
    public string Value { get; }
}
public sealed record Quantity
{
    public Quantity(decimal amount, UomId uom) { ArgumentNullException.ThrowIfNull(uom); Amount = amount; Uom = uom; }
    public decimal Amount { get; }
    public UomId Uom { get; }
}
public sealed record MonetaryAmount
{
    public MonetaryAmount(decimal amount, CurrencyId currency) { ArgumentNullException.ThrowIfNull(currency); Amount = amount; Currency = currency; }
    public decimal Amount { get; }
    public CurrencyId Currency { get; }
}
