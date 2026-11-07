using Hamgam.Foundation.Contracts;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class OrdinalWindowTests
{
    private static int SqlBinaryCandidate(string a, string b)
    {
        var x = InternalIdentityKeyV1.Encode(a).AsSpan(2).ToArray(); var y = InternalIdentityKeyV1.Encode(b).AsSpan(2).ToArray();
        for (var i = 0; i < Math.Max(x.Length, y.Length); i++) { var d = (i < x.Length ? x[i] : 0) - (i < y.Length ? y[i] : 0); if (d != 0) return d; }
        return x.Length.CompareTo(y.Length);
    }
    [Fact] public void PrefixZeroAndMaximumLengthMatchOrdinalBeforeTakingWindow()
    {
        string[] ids = ["b", "a\0", "a", "aa", "a ", "A", "a\0\0", "a\0x", "é", "\ud800", new string('a',128), "aaa", "a\0\u0100"];
        var expected = ids.OrderBy(x => x, StringComparer.Ordinal).ToArray();
        var candidate = ids.OrderBy(x => x, Comparer<string>.Create(SqlBinaryCandidate)).ToArray();
        Assert.Equal(expected, candidate); Assert.Equal(expected.Take(6), candidate.Take(6));
        Assert.NotEqual(InternalIdentityKeyV1.Encode("a").AsSpan().SequenceCompareTo(InternalIdentityKeyV1.Encode("A\0")) < 0, StringComparer.Ordinal.Compare("a", "A\0") < 0);
    }
}
