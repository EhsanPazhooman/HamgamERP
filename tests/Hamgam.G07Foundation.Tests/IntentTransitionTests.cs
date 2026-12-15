using Hamgam.Application.CommandRecovery;
using Xunit;

namespace Hamgam.G07Foundation.Tests;

public sealed class IntentTransitionTests
{
    [Fact]
    public void MissingLegacyEvidenceNeverBecomesProofOfNonExecution()
    {
        foreach (var action in Enum.GetValues<IntentAction>())
            Assert.Equal(IntentDecision.ManualReview, IntentTransitions.Decide(IntentState.Missing, action, false, false, 0, 0));
    }

    [Fact]
    public void MissingNewIdentityCanBeFencedButCannotExecute()
    {
        Assert.Equal(IntentDecision.Fence, IntentTransitions.Decide(IntentState.Missing, IntentAction.Fence, true, false, 0, 0));
        Assert.Equal(IntentDecision.Reject, IntentTransitions.Decide(IntentState.Missing, IntentAction.Execute, true, false, 0, 0));
        Assert.Equal(IntentDecision.Prepare, IntentTransitions.Decide(IntentState.Missing, IntentAction.Prepare, true, false, 0, 0));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TerminalFenceCannotBeResurrected(int action)
        => Assert.Equal(IntentDecision.Reject, IntentTransitions.Decide(IntentState.Fenced, (IntentAction)action, true, true, 1, 0));

    [Fact]
    public void PreparedExecutionRequiresMatchingEvidenceAndCurrentGeneration()
    {
        Assert.Equal(IntentDecision.Conflict, IntentTransitions.Decide(IntentState.Prepared, IntentAction.Execute, true, false, 1, 1));
        Assert.Equal(IntentDecision.Reject, IntentTransitions.Decide(IntentState.Prepared, IntentAction.Execute, true, true, 1, 0));
        Assert.Equal(IntentDecision.Execute, IntentTransitions.Decide(IntentState.Prepared, IntentAction.Execute, true, true, 1, 1));
    }

    [Fact]
    public void CommittedOutcomeIsReplayedOnlyForMatchingEvidence()
    {
        Assert.Equal(IntentDecision.Replay, IntentTransitions.Decide(IntentState.Committed, IntentAction.Fence, true, true, 0, 0));
        Assert.Equal(IntentDecision.Conflict, IntentTransitions.Decide(IntentState.Committed, IntentAction.Prepare, true, false, 0, 0));
        Assert.Equal(IntentDecision.Reject, IntentTransitions.Decide(IntentState.Rejected, IntentAction.Execute, true, true, 0, 0));
    }
}
