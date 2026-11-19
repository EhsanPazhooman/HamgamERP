using System;
using System.Globalization;

namespace Hamgam.Sales.Domain;

// Customer Orders only. Formatting and lookup do not allocate or authorize numbers.
public static class CustomerOrderNumberPolicy
{
    internal static string Format(long sequence)
    {
        if (sequence < 1) throw new ArgumentOutOfRangeException(nameof(sequence));
        return "CO-" + sequence.ToString("D6", CultureInfo.InvariantCulture);
    }

    public static bool TryParseLookup(string? input, out long sequence)
    {
        sequence = 0;
        if (input is null) return false;
        var value = input.AsSpan().Trim();
        if (value.Length <= 3 || !value[..3].Equals("CO-".AsSpan(), StringComparison.OrdinalIgnoreCase)) return false;
        foreach (var character in value[3..])
        {
            var digit = character switch
            {
                >= '0' and <= '9' => character - '0',
                >= '\u06f0' and <= '\u06f9' => character - '\u06f0',
                >= '\u0660' and <= '\u0669' => character - '\u0660',
                _ => -1
            };
            if (digit < 0 || sequence > (long.MaxValue - digit) / 10) { sequence = 0; return false; }
            sequence = sequence * 10 + digit;
        }
        if (sequence > 0) return true;
        sequence = 0;
        return false;
    }

    // Produce the canonical issued representation only for a valid lookup value.
    // This is a pure conversion; it neither issues nor reserves a number.
    internal static bool TryNormalizeLookup(string? input, out string? normalized)
    {
        if (TryParseLookup(input, out var sequence))
        {
            normalized = Format(sequence);
            return true;
        }
        normalized = null;
        return false;
    }
}
