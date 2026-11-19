using System;

namespace Hamgam.Sales.Domain;

// Pure decision logic for an already scoped and authoritatively loaded key.
// Storage, canonicalization, locking, authorization and recovery remain separate.
internal enum CreateReplayState { Missing, InProgress, Committed, OutcomeUnknown, Expired }
internal enum CreateReplayDecision { MayBegin, Replay, Conflict, Pending, Recover, ExpiredUncertain }

internal static class CustomerOrderCreateReplayPolicy
{
    internal static readonly TimeSpan MinimumRetention = TimeSpan.FromDays(90);

    internal static CreateReplayDecision Decide(CreateReplayState state, ReadOnlySpan<byte> storedRequest,
        ReadOnlySpan<byte> incomingRequest, bool hasOriginalResult)
    {
        if (incomingRequest.IsEmpty) throw new ArgumentException("Canonical request is required.", nameof(incomingRequest));
        if (state == CreateReplayState.Missing) return CreateReplayDecision.MayBegin;
        // Expired cannot be treated as missing: absence of retained evidence is not proof of non-commit.
        if (state == CreateReplayState.Expired) return CreateReplayDecision.ExpiredUncertain;
        if (storedRequest.IsEmpty) throw new InvalidOperationException("Stored request evidence is unavailable.");
        if (!storedRequest.SequenceEqual(incomingRequest)) return CreateReplayDecision.Conflict;
        return state switch
        {
            CreateReplayState.InProgress => CreateReplayDecision.Pending,
            CreateReplayState.OutcomeUnknown => CreateReplayDecision.Recover,
            CreateReplayState.Committed when hasOriginalResult => CreateReplayDecision.Replay,
            CreateReplayState.Committed => throw new InvalidOperationException("Original committed result is unavailable."),
            _ => throw new ArgumentOutOfRangeException(nameof(state))
        };
    }

    // Elapsed retention alone never authorizes deletion or loss of a safety tombstone.
    internal static bool MinimumRetentionElapsed(DateTimeOffset committedAt, DateTimeOffset now) =>
        now >= committedAt && now - committedAt >= MinimumRetention;
}
