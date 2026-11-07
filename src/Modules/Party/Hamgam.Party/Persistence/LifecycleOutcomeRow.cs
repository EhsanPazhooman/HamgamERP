using System;

namespace Hamgam.Party.Persistence;

// Candidate storage only. No runtime registration or claim of transaction safety.
// Complete request and outcome bytes are retained; neither expiry nor deletion is configured.
public sealed class LifecycleOutcomeRow
{
    private byte[] _scope = null!, _request = null!, _outcome = null!;
    private LifecycleOutcomeRow() { }
    public LifecycleOutcomeRow(byte[] scope, byte[] request, byte[] outcome, string actor, DateTimeOffset completedAt)
    {
        ArgumentNullException.ThrowIfNull(scope); ArgumentNullException.ThrowIfNull(request); ArgumentNullException.ThrowIfNull(outcome);
        ArgumentException.ThrowIfNullOrWhiteSpace(actor);
        _scope = (byte[])scope.Clone(); _request = (byte[])request.Clone(); _outcome = (byte[])outcome.Clone(); Actor = actor; CompletedAt = completedAt;
    }
    public long Id { get; private set; }
    public byte[] Scope => (byte[])_scope.Clone();
    public byte[] Request => (byte[])_request.Clone();
    public byte[] Outcome => (byte[])_outcome.Clone();
    public string Actor { get; private set; } = null!;
    public DateTimeOffset CompletedAt { get; private set; }
}
