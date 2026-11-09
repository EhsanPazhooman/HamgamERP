using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Xunit;

public sealed class BusinessNumberFeasibilityTests
{
    private static CustomerOrder Order(string number, string company = "company") =>
        new(new("technical-id"), new(company), new("relationship"), new(number));

    [Fact]
    public void Production_row_round_trips_exact_utf16_code_units_without_truncation()
    {
        var values = new[]
        {
            "ABC-123", "Case", "case", "trailing ", "embedded\0null",
            "\u00e9", "e\u0301", "supplementary-\U0001F600", "unpaired-\ud800-X\udc00",
            new string('x', 2000) + "-tail\0"
        };
        foreach (var value in values)
        {
            var original = Order(value); var row = new CustomerOrderRow(original); var restored = row.ToDomain();
            Assert.Equal(value, restored.BusinessNumber.Value);
            Assert.Equal(original.BusinessNumber, restored.BusinessNumber);
            Assert.Equal(checked(value.Length * 2), row.Number.Length);
            Assert.Equal(original.Id, restored.Id); Assert.NotEqual((object)restored.Id, restored.BusinessNumber);
        }
    }

    [Fact]
    public void Distinct_ordinal_values_remain_distinct_in_value_and_actual_row_bytes()
    {
        var pairs = new (string Left, string Right)[]
        {
            ("ABC", "abc"), ("value", "value "), ("a", "a\0"),
            ("\u00e9", "e\u0301"), ("prefix", "prefix-suffix"),
            ("\ud800", "\ud801"), (new string('x', 1200) + "a", new string('x', 1200) + "b")
        };
        foreach (var (left, right) in pairs)
        {
            Assert.NotEqual(new CustomerOrderBusinessNumber(left), new CustomerOrderBusinessNumber(right));
            Assert.False(new CustomerOrderRow(Order(left)).Number.SequenceEqual(new CustomerOrderRow(Order(right)).Number));
        }
    }

    [Fact]
    public void Number_bytes_are_defensive_and_not_technical_identity_bytes()
    {
        var row = new CustomerOrderRow(new CustomerOrder(new("same"), new("company"), new("relationship"), new("same"))); var bytes = row.Number;
        bytes[0] ^= 0xff;
        Assert.False(bytes.SequenceEqual(row.Number));
        Assert.NotEqual(row.Id, row.Number);
        Assert.Equal("same", row.ToDomain().BusinessNumber.Value);
    }

    [Fact]
    public void Company_scope_is_distinct_while_number_value_is_the_same()
    {
        var first = new CustomerOrderRow(Order("same", "A")); var second = new CustomerOrderRow(Order("same", "B"));
        Assert.True(first.Number.SequenceEqual(second.Number));
        Assert.False(first.CompanyKey.SequenceEqual(second.CompanyKey));
        Assert.Equal("A", first.ToDomain().Company.Value); Assert.Equal("B", second.ToDomain().Company.Value);
    }

    [Fact]
    public void Object_type_is_part_of_conceptual_scope_not_an_implemented_global_resolver()
    {
        // BR-SHARED-011 conceptual comparison only; no second production type or store exists here.
        var company = new CompanyId("A"); var number = new CustomerOrderBusinessNumber("same");
        var customerOrderScope = (company, ObjectType: "CustomerOrder", number.Value);
        var anotherObjectTypeScope = (company, ObjectType: "AnotherBusinessObjectType", number.Value);
        Assert.NotEqual(customerOrderScope, anotherObjectTypeScope);
        Assert.Equal(customerOrderScope.Value, anotherObjectTypeScope.Value);
    }

    [Fact]
    public void Existing_value_validation_rejects_null_empty_and_whitespace_only()
    {
        Assert.Throws<ArgumentNullException>(() => new CustomerOrderBusinessNumber(null!));
        Assert.ThrowsAny<ArgumentException>(() => new CustomerOrderBusinessNumber(""));
        Assert.ThrowsAny<ArgumentException>(() => new CustomerOrderBusinessNumber("  "));
        Assert.Equal(" x ", new CustomerOrderBusinessNumber(" x ").Value);
    }
}
