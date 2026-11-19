using Hamgam.Sales.Domain;
using Xunit;

public sealed class CustomerOrderCreateReplayPolicyTests
{
    private static readonly byte[] Request = [1, 2, 3];
    private static readonly byte[] Other = [1, 2, 4];

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 3)]
    [InlineData(2, 1)]
    [InlineData(3, 4)]
    [InlineData(4, 5)]
    public void Matching_request_has_expected_outcome(int state, int expected) =>
        Assert.Equal((CreateReplayDecision)expected, CustomerOrderCreateReplayPolicy.Decide((CreateReplayState)state, Request, Request, true));

    [Fact]
    public void Different_request_conflicts_but_expiry_never_allows_reexecution()
    {
        foreach (var state in new[] { CreateReplayState.InProgress, CreateReplayState.Committed, CreateReplayState.OutcomeUnknown })
            Assert.Equal(CreateReplayDecision.Conflict, CustomerOrderCreateReplayPolicy.Decide(state, Request, Other, true));
        Assert.Equal(CreateReplayDecision.ExpiredUncertain, CustomerOrderCreateReplayPolicy.Decide(CreateReplayState.Expired, [], Other, false));
    }

    [Fact]
    public void Missing_evidence_fails_closed()
    {
        Assert.Throws<InvalidOperationException>(() => CustomerOrderCreateReplayPolicy.Decide(CreateReplayState.Committed, Request, Request, false));
        Assert.Throws<InvalidOperationException>(() => CustomerOrderCreateReplayPolicy.Decide(CreateReplayState.InProgress, [], Request, false));
        Assert.Throws<ArgumentException>(() => CustomerOrderCreateReplayPolicy.Decide(CreateReplayState.Missing, [], [], false));
    }

    [Fact]
    public void Retention_requires_at_least_ninety_days()
    {
        var created = DateTimeOffset.UnixEpoch;
        Assert.False(CustomerOrderCreateReplayPolicy.MinimumRetentionElapsed(created, created.AddDays(90).AddTicks(-1)));
        Assert.True(CustomerOrderCreateReplayPolicy.MinimumRetentionElapsed(created, created.AddDays(90)));
        Assert.False(CustomerOrderCreateReplayPolicy.MinimumRetentionElapsed(created, created.AddDays(-1)));
    }
}
