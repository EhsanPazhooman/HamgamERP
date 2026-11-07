using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class IdentityKeyTests
{
    [Fact] public void BoundAndValidation()
    {
        var maximum = new string('x', 128);
        Assert.Equal(maximum, new CompanyId(maximum).Value);
        Assert.Equal(maximum, new PersonId(maximum).Value);
        Assert.Equal(maximum, new CustomerRelationshipId(maximum).Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => new CompanyId(maximum + "x"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PersonId(maximum + "x"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new CustomerRelationshipId(maximum + "x"));
        Assert.Throws<ArgumentException>(() => new CompanyId(" "));
        Assert.Throws<ArgumentException>(() => new PersonId(""));
        Assert.Throws<ArgumentException>(() => new CustomerRelationshipId("\t"));
    }
    [Fact] public void ExactCodeUnitsRoundTripAndRemainDistinct()
    {
        string[] values = ["a", "A", "a ", "a\0", "é", "e\u0301", "\U0001F600", "\ud800", "\udfff", "\uffff", new string('x', 128)];
        var encoded = values.Select(InternalIdentityKeyV1.Encode).ToArray();
        Assert.Equal(values.Length, encoded.Select(Convert.ToHexString).Distinct(StringComparer.Ordinal).Count());
        for (var i = 0; i < values.Length; i++)
        {
            Assert.Equal(values[i], InternalIdentityKeyV1.Decode(encoded[i]));
            Assert.Equal(encoded[i], InternalIdentityKeyV1.Encode(values[i]));
        }
        Assert.Equal(new byte[] { 0, 1, 0, 97 }, encoded[0]);
        Assert.NotEqual<PartyReference>(new PartyReference.Person(new("a")), new PartyReference.Company(new("a")));
        Assert.Throws<ArgumentException>(() => InternalIdentityKeyV1.Decode([0, 2, 0, 97]));
        Assert.Throws<ArgumentException>(() => InternalIdentityKeyV1.Decode([0, 1, 0, 97, 0]));
        Assert.Throws<ArgumentException>(() => InternalIdentityKeyV1.Decode([0]));
        Assert.Throws<ArgumentException>(() => InternalIdentityKeyV1.Decode([0, 0]));
        Assert.Throws<ArgumentException>(() => InternalIdentityKeyV1.Decode([0, 129]));
        Assert.Throws<ArgumentNullException>(() => InternalIdentityKeyV1.Decode(null!));
    }
}
