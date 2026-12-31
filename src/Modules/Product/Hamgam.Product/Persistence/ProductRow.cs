using System;
using System.Linq;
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
        Code = product.Code;
        DisplayName = product.DisplayName;
        SetSalesPrice(product.SalesUnitPrice);
        Uom = product.Uom?.Value;
    }
    public byte[] Id => (byte[])_id.Clone();
    public byte[] CompanyKey => (byte[])_companyKey.Clone();
    public ProductKind Kind { get; private set; }
    public string Code { get; private set; } = null!;
    internal void SetCode(string code) => Code = Domain.Product.NormalizeCode(code);
    public string? DisplayName { get; private set; }
    internal void SetDisplayName(string displayName) => DisplayName = Domain.Product.NormalizeDisplayName(displayName);
    public byte[]? SalesUnitPriceBits { get; private set; }
    public string? Uom { get; private set; }
    internal void SetUom(UomId uom) => Uom = uom.Value;
    public byte[] Version { get; private set; } = null!;
    internal void SetSalesPrice(MonetaryAmount? price)
    {
        if (price is not null && (Kind != ProductKind.Good || !Domain.Product.IsValidSalesPrice(price)))
            throw new ArgumentException("Invalid sales unit price.", nameof(price));
        SalesUnitPriceBits = price is null ? null : decimal.GetBits(price.Amount).SelectMany(BitConverter.GetBytes).ToArray();
    }
    public Domain.Product ToDomain() => new(new ProductId(InternalIdentityKeyV1.Decode(_id)), new CompanyId(InternalIdentityKeyV1.Decode(_companyKey)), Kind, DisplayName,
        SalesUnitPriceBits is null ? null : new MonetaryAmount(new decimal(Enumerable.Range(0, 4).Select(i => BitConverter.ToInt32(SalesUnitPriceBits, i * 4)).ToArray()), new CurrencyId("IRR")),
        Version is null ? null : Convert.ToBase64String(Version), Uom is null ? null : new UomId(Uom), Code);
}
