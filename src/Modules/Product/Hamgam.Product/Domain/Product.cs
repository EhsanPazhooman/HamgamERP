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
    public Product(ProductId id, CompanyId company, ProductKind kind, string? displayName = null)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company);
        if (kind is not ProductKind.Good and not ProductKind.Service) throw new ArgumentOutOfRangeException(nameof(kind));
        if (displayName?.Length > 200) throw new ArgumentException("Display name is too long.", nameof(displayName));
        Id = id; Company = company; Kind = kind; DisplayName = displayName;
    }
    public ProductId Id { get; }
    public CompanyId Company { get; }
    public ProductKind Kind { get; }
    public string? DisplayName { get; }
}
