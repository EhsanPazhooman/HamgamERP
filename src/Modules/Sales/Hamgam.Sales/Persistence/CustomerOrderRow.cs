using System;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;

namespace Hamgam.Sales.Persistence;

// Offline candidate only. The unbounded number bytes have no unique index.
public sealed class CustomerOrderRow
{
    private byte[] _id = null!, _companyKey = null!, _relationshipKey = null!, _number = null!;
    private CustomerOrderRow() { }
    public CustomerOrderRow(CustomerOrder order)
    {
        ArgumentNullException.ThrowIfNull(order);
        // This offline row has no line, decision, or version representation. Never
        // silently discard material data while a complete physical mapping is undecided.
        if (order.State != CustomerOrderState.Open || order.Lines.Count != 0 || order.Notes is not null)
            throw new InvalidOperationException("The offline row only represents empty Open Customer Orders.");
        _id = InternalIdentityKeyV1.Encode(order.Id.Value);
        _companyKey = InternalIdentityKeyV1.Encode(order.Company.Value);
        _relationshipKey = InternalIdentityKeyV1.Encode(order.Relationship.Value);
        _number = EncodeNumber(order.BusinessNumber.Value);
        State = (int)order.State;
    }
    public byte[] Id => (byte[])_id.Clone();
    public byte[] CompanyKey => (byte[])_companyKey.Clone();
    public byte[] RelationshipKey => (byte[])_relationshipKey.Clone();
    public byte[] Number => (byte[])_number.Clone();
    public int State { get; private set; }
    public CustomerOrder ToDomain()
    {
        if (State != (int)CustomerOrderState.Open) throw new InvalidOperationException("Unsupported persisted Customer Order state.");
        return new(new(InternalIdentityKeyV1.Decode(_id)), new(InternalIdentityKeyV1.Decode(_companyKey)),
            new(InternalIdentityKeyV1.Decode(_relationshipKey)), new(DecodeNumber(_number)));
    }
    // Preserve all UTF-16 code units, including unpaired surrogates and trailing nulls.
    private static byte[] EncodeNumber(string value)
    {
        var bytes = new byte[checked(value.Length * 2)];
        for (var i = 0; i < value.Length; i++) { bytes[2 * i] = (byte)(value[i] >> 8); bytes[2 * i + 1] = (byte)value[i]; }
        return bytes;
    }
    private static string DecodeNumber(byte[] bytes)
    {
        if (bytes.Length % 2 != 0) throw new InvalidOperationException("Invalid Business Number encoding.");
        var chars = new char[bytes.Length / 2];
        for (var i = 0; i < chars.Length; i++) chars[i] = (char)((bytes[2 * i] << 8) | bytes[2 * i + 1]);
        return new string(chars);
    }
}
