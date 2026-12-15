using System;

namespace Hamgam.Application.CommandRecovery;

// Inactive protocol building block. Callers must serialize every transition with
// all business writers in the same authoritative database transaction. These
// decisions alone provide neither persistence nor a fencing guarantee.
internal enum IntentState { Missing, Prepared, Committed, Rejected, Fenced }
internal enum IntentAction { Prepare, Execute, Fence }
internal enum IntentDecision { Prepare, Execute, Fence, Replay, Reject, Conflict, ManualReview }

internal static class IntentTransitions
{
    // Matches must be established from complete, versioned evidence, not a hash.
    // Missing legacy evidence is not equivalent to a never-used identity.
    internal static IntentDecision Decide(IntentState state, IntentAction action,
        bool trustedNewProtocolIdentity, bool evidenceMatches, long currentGeneration, long presentedGeneration)
    {
        if (!Enum.IsDefined(state) || !Enum.IsDefined(action) || currentGeneration < 0 || presentedGeneration < 0)
            throw new ArgumentOutOfRangeException();
        if (state == IntentState.Missing)
        {
            if (!trustedNewProtocolIdentity) return IntentDecision.ManualReview;
            return action switch
            {
                IntentAction.Prepare when presentedGeneration == 0 => IntentDecision.Prepare,
                IntentAction.Fence => IntentDecision.Fence,
                _ => IntentDecision.Reject
            };
        }
        if (state == IntentState.Fenced) return IntentDecision.Reject;
        if (!evidenceMatches) return IntentDecision.Conflict;
        if (state == IntentState.Committed) return IntentDecision.Replay;
        if (state == IntentState.Rejected) return IntentDecision.Reject;
        if (action == IntentAction.Fence) return IntentDecision.Fence;
        if (presentedGeneration != currentGeneration) return IntentDecision.Reject;
        return action == IntentAction.Prepare ? IntentDecision.Replay : IntentDecision.Execute;
    }
}
