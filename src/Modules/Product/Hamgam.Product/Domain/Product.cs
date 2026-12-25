using System;
using Hamgam.Foundation.Contracts;

namespace Hamgam.Product.Domain;

public sealed record ProductId
{
    public ProductId(string value) { InternalIdentityKeyV1.Validate(value); Value = value; }
    public string Value { get; }
}
public enum ProductKind { Good = 1, Service = 2 }
public sealed class Product
{
    public Product(ProductId id, CompanyId company, ProductKind kind, string? displayName = null, MonetaryAmount? salesUnitPrice = null, string? version = null, UomId? uom = null)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company);
        if (kind is not ProductKind.Good and not ProductKind.Service) throw new ArgumentOutOfRangeException(nameof(kind));
        if (displayName?.Length > 200) throw new ArgumentException("Display name is too long.", nameof(displayName));
        if (salesUnitPrice is not null && (kind != ProductKind.Good || !IsValidSalesPrice(salesUnitPrice)))
            throw new ArgumentException("Goods require a positive IRR sales unit price.", nameof(salesUnitPrice));
        if (uom is not null && kind != ProductKind.Good) throw new ArgumentException("Only Goods have a configured unit.", nameof(uom));
        if (uom is not null) InternalIdentityKeyV1.Validate(uom.Value);
        Uom = uom;
        Id = id; Company = company; Kind = kind; DisplayName = displayName; SalesUnitPrice = salesUnitPrice; Version = version;
    }
    public ProductId Id { get; }
    public CompanyId Company { get; }
    public ProductKind Kind { get; }
    public string? DisplayName { get; }
    public MonetaryAmount? SalesUnitPrice { get; }
    public string? Version { get; }
    public UomId? Uom { get; }
    public static bool IsValidSalesPrice(MonetaryAmount? price) => price is { Amount: > 0 } && price.Currency.Value == "IRR";
}
