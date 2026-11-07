using System.Collections.Concurrent;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class LifecycleBucketTests
{
    private sealed class ConstantHash : ILifecycleBucketHash { public byte[] Hash(byte[] fullScope) => [42]; }
    private sealed class FakeTransactions
    {
        private readonly SemaphoreSlim mutex = new(1, 1);
        private readonly List<(byte[] Scope, byte[] Request, int Value)> outcomes = [];
        public bool FailBefore, LoseResponse, LookupUnavailable;
        public int Facts;
        public async Task Hold() => await mutex.WaitAsync();
        public void Release() => mutex.Release();
        public async Task<(string Code, int Value)> Execute(byte[] scope, byte[] request)
        {
            if (!await mutex.WaitAsync(0)) return ("InProgress", 0);
            try
            {
                var saved = outcomes.SingleOrDefault(x => x.Scope.AsSpan().SequenceEqual(scope));
                if (saved.Scope is not null) return saved.Request.AsSpan().SequenceEqual(request) ? ("Replay", saved.Value) : ("Conflict", 0);
                if (FailBefore) return ("TechnicalFailure", 0);
                var value = Facts + 1; outcomes.Add((scope, request, value)); Facts = value;
                if (LoseResponse)
                {
                    if (LookupUnavailable) return ("UnknownOutcome", 0);
                    return ("Replay", outcomes.Single(x => x.Scope.AsSpan().SequenceEqual(scope)).Value);
                }
                return ("Success", value);
            }
            finally { mutex.Release(); }
        }
    }
    [Fact] public async Task DeliberateBucketCollisionDoesNotConfuseFullScopedIdentities()
    {
        var hash = new ConstantHash(); var a = new byte[] { 1 }; var b = new byte[] { 2 };
        Assert.Equal(hash.Hash(a), hash.Hash(b)); var fake = new FakeTransactions();
        Assert.Equal(("Success", 1), await fake.Execute(a, [7])); Assert.Equal(("Success", 2), await fake.Execute(b, [7]));
        Assert.Equal(("Replay", 1), await fake.Execute(a, [7])); Assert.Equal(("Conflict", 0), await fake.Execute(a, [8])); Assert.Equal(2, fake.Facts);
    }
    [Fact] public async Task UnknownCommitRecoveryDoesNotExecuteAgain()
    {
        var fake = new FakeTransactions { LoseResponse = true, LookupUnavailable = true };
        Assert.Equal(("UnknownOutcome", 0), await fake.Execute([1], [9])); Assert.Equal(1, fake.Facts);
        fake.LookupUnavailable = false; Assert.Equal(("Replay", 1), await fake.Execute([1], [9])); Assert.Equal(1, fake.Facts);
    }
    [Fact] public async Task PrecommitFailureLeavesNoOutcomeOrFact()
    {
        var fake = new FakeTransactions { FailBefore = true };
        Assert.Equal(("TechnicalFailure", 0), await fake.Execute([1], [1])); Assert.Equal(0, fake.Facts);
        fake.FailBefore = false; Assert.Equal(("Success", 1), await fake.Execute([1], [1]));
    }
    [Fact] public async Task SqlLockRejectsMissingTransactionWithoutOpeningConnection()
    {
        using var db = OfflinePartyContext.Create();
        await Assert.ThrowsAsync<InvalidOperationException>(() => new SqlLifecycleBucketLock().AcquireAsync(db, [1], TestContext.Current.CancellationToken));
    }
    [Fact] public async Task ContendedBucketReportsInProgressAndLaterSameRequestReplays()
    {
        var fake = new FakeTransactions(); await fake.Hold();
        Assert.Equal(("InProgress", 0), await fake.Execute([1], [3])); Assert.Equal(0, fake.Facts);
        fake.Release(); Assert.Equal(("Success", 1), await fake.Execute([1], [3]));
        Assert.Equal(("Replay", 1), await fake.Execute([1], [3])); Assert.Equal(1, fake.Facts);
    }
}
