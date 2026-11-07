using System;

namespace Hamgam.Foundation.Contracts;

// V1: two-byte unsigned big-endian code-unit count, followed by each UTF-16
// code unit as two big-endian bytes. The version is selected by this codec's
// name; it is not an extra byte in the key. No Unicode transcoding occurs.
public static class InternalIdentityKeyV1
{
    public const int MaximumCodeUnits = 128;
    public const int MaximumBytes = 2 + MaximumCodeUnits * 2;
    public static void Validate(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        if (value.Length > MaximumCodeUnits) throw new ArgumentOutOfRangeException(nameof(value));
    }
    public static byte[] Encode(string value)
    {
        Validate(value);
        var bytes = new byte[2 + value.Length * 2];
        bytes[0] = (byte)(value.Length >> 8); bytes[1] = (byte)value.Length;
        for (var i = 0; i < value.Length; i++) { bytes[2 + i * 2] = (byte)(value[i] >> 8); bytes[3 + i * 2] = (byte)value[i]; }
        return bytes;
    }
    public static string Decode(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        if (bytes.Length < 2) throw new ArgumentException("Invalid identity key.", nameof(bytes));
        var length = (bytes[0] << 8) | bytes[1];
        if (length > MaximumCodeUnits || bytes.Length != 2 + length * 2) throw new ArgumentException("Invalid identity key.", nameof(bytes));
        var chars = new char[length];
        for (var i = 0; i < length; i++) chars[i] = (char)((bytes[2 + i * 2] << 8) | bytes[3 + i * 2]);
        var value = new string(chars); Validate(value); return value;
    }
}
