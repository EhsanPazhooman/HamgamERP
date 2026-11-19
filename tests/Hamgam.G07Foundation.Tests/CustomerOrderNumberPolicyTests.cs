using Hamgam.Sales.Domain;
using Xunit;

public sealed class CustomerOrderNumberPolicyTests
{
    [Theory]
    [InlineData(1L, "CO-000001")]
    [InlineData(999999L, "CO-999999")]
    [InlineData(1000000L, "CO-1000000")]
    [InlineData(long.MaxValue, "CO-9223372036854775807")]
    public void Formats_approved_sequence(long value, string expected) => Assert.Equal(expected, CustomerOrderNumberPolicy.Format(value));

    [Theory]
    [InlineData(" CO-000001 ", 1L)]
    [InlineData("co-۰۰۰۰۰۱", 1L)]
    [InlineData("Co-٠٠٠١٢٣", 123L)]
    [InlineData("CO-۰٠0۱۲٣", 123L)]
    [InlineData("CO-9223372036854775807", long.MaxValue)]
    [InlineData("CO-0000000000000000000000000001", 1L)]
    public void Parses_approved_lookup_forms(string value, long expected)
    {
        Assert.True(CustomerOrderNumberPolicy.TryParseLookup(value, out var actual));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)] [InlineData("")] [InlineData("CO-")] [InlineData("CO-0")]
    [InlineData("CO--1")] [InlineData("SO-1")] [InlineData("CO-1 2")]
    [InlineData("CO-9223372036854775808")] [InlineData("CO-１２")]
    public void Invalid_lookup_is_rejected(string? value)
    {
        Assert.False(CustomerOrderNumberPolicy.TryParseLookup(value, out var number));
        Assert.Equal(0, number);
    }

    [Fact] public void Nonpositive_sequence_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => CustomerOrderNumberPolicy.Format(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => CustomerOrderNumberPolicy.Format(-1));
    }

    [Theory]
    [InlineData("  co-۰۰۰٠01 ", "CO-000001")]
    [InlineData("CO-0001000000", "CO-1000000")]
    [InlineData("co-٩٢٢٣٣٧٢٠٣٦٨٥٤٧٧٥٨٠٧", "CO-9223372036854775807")]
    public void Normalizes_lookup_to_the_canonical_issued_value(string input, string expected)
    {
        Assert.True(CustomerOrderNumberPolicy.TryNormalizeLookup(input, out var normalized));
        Assert.Equal(expected, normalized);
    }

    [Fact] public void Invalid_lookup_has_no_canonical_value()
    {
        Assert.False(CustomerOrderNumberPolicy.TryNormalizeLookup("CO-9223372036854775808", out var value));
        Assert.Null(value);
    }
}
