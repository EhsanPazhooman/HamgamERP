using System;
using Hamgam.Foundation.Contracts;
using Hamgam.Product.Domain;

namespace Hamgam.Product.Persistence;

public sealed class ProductRow
{
    private byte[] _id = null!;
    private byte[] _companyKey = null!;
    private ProductRow() { }
    public ProductRow(Domain.Product product)
    {
        ArgumentNullException.ThrowIfNull(product);
        _id = InternalIdentityKeyV1.Encode(product.Id.Value);
        _companyKey = InternalIdentityKeyV1.Encode(product.Company.Value);
        Kind = product.Kind;
        DisplayName = product.DisplayName;
    }
    public byte[] Id => (byte[])_id.Clone();
    public byte[] CompanyKey => (byte[])_companyKey.Clone();
    public ProductKind Kind { get; private set; }
    public string? DisplayName { get; private set; }
    public Domain.Product ToDomain() => new(new ProductId(InternalIdentityKeyV1.Decode(_id)), new CompanyId(InternalIdentityKeyV1.Decode(_companyKey)), Kind, DisplayName);
}
