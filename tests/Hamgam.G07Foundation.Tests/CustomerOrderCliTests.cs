using Xunit;

public sealed class CustomerOrderCliTests
{
    [Fact]
    public void Missing_confirmation_is_rejected()
    {
        using var output = new StringWriter();
        Assert.Equal(2, CustomerOrderCli.Run(["--customer-order-create"], output, null));
        Assert.Contains("no order was created", output.ToString());
    }

    [Fact]
    public void Duplicate_or_missing_identifiers_are_rejected()
    {
        using var output = new StringWriter();
        Assert.Equal(2, CustomerOrderCli.Run(["--confirm-real-order", "--relationship", "a", "--relationship", "b"], output, "key"));
        Assert.Equal(2, CustomerOrderCli.Run(["--confirm-real-order", "--relationship", "a"], output, null));
    }

    [Fact]
    public void Complete_input_remains_blocked_without_a_trusted_boundary()
    {
        using var output = new StringWriter();
        Assert.Equal(1, CustomerOrderCli.Run(["--confirm-real-order", "--relationship", "example"], output, "secret-key"));
        Assert.Contains("no order was created", output.ToString());
        Assert.DoesNotContain("secret-key", output.ToString());
    }
}
