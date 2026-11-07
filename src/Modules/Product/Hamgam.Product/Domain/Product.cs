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
    public Product(ProductId id, CompanyId company, ProductKind kind)
    {
        ArgumentNullException.ThrowIfNull(id); ArgumentNullException.ThrowIfNull(company);
        if (kind is not ProductKind.Good and not ProductKind.Service) throw new ArgumentOutOfRangeException(nameof(kind));
        Id = id; Company = company; Kind = kind;
    }
    public ProductId Id { get; }
    public CompanyId Company { get; }
    public ProductKind Kind { get; }
}
