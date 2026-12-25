using System;
using System.Linq;

namespace Hamgam.Party.Domain;

public sealed class CustomerMasterData
{
    public CustomerMasterData(string? name, string? code, string? type, string? phone, string? address, string? nationalIdentifier)
    {
        Name = Required(name, 200);
        Code = Required(code, 128);
        PartyKind = type switch { "Person" => 1, "Company" => 2, _ => throw new ArgumentException("Invalid customer type.") };
        Phone = Optional(NormalizeDigits(phone), 50);
        Address = Optional(address, 2000);
        NationalIdentifier = Optional(NormalizeDigits(nationalIdentifier), 11);
        if (NationalIdentifier is not null && (NationalIdentifier.Length != (PartyKind == 1 ? 10 : 11) || NationalIdentifier.Any(c => c < '0' || c > '9')))
            throw new ArgumentException("Invalid national identifier.");
    }
    public string Name { get; }
    public string Code { get; }
    public byte PartyKind { get; }
    public string? Phone { get; }
    public string? Address { get; }
    public string? NationalIdentifier { get; }
    private static string Required(string? value, int max) => Optional(value, max) ?? throw new ArgumentException("Required customer field.");
    private static string? Optional(string? value, int max)
    {
        value = value?.Trim();
        if (value?.Length > max) throw new ArgumentException("Customer field exceeds maximum length.");
        return string.IsNullOrEmpty(value) ? null : value;
    }
    public static string? NormalizeDigits(string? value) => value is null ? null : new string(value.Select(c => c switch
    {
        >= '\u06f0' and <= '\u06f9' => (char)('0' + c - '\u06f0'),
        >= '\u0660' and <= '\u0669' => (char)('0' + c - '\u0660'),
        _ => c
    }).ToArray());
}
