using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class LifecycleOrchestratorTests
{
    private static readonly CompanyId Company = new("company"); private static readonly ActorId Actor = new("actor");
    private static readonly LifecycleRequest Request = new(new("id"), CustomerRelationshipState.Inactive, new("v1"));
    private sealed class ConstantHash : ILifecycleBucketHash { public byte[] Hash(byte[] scope) => [1]; }
    private sealed class Factory : ILifecycleUnitFactory
    {
        public List<LifecycleOutcomeRow> Committed = []; public CustomerRelationship Row = new(new("id"), new PartyReference.Person(new("person")), Company);
        public List<string> Calls = []; public bool Contend, FailStore, LoseResponse, FailRecovery; public int Stages, Facts, Begins; public string Version = "v1";
        public Task<ILifecycleUnit> BeginAsync(CancellationToken ct) { Begins++; Calls.Add("begin"); if (Begins > 1 && FailRecovery) throw new InvalidOperationException(); return Task.FromResult<ILifecycleUnit>(new Unit(this)); }
        private sealed class Unit(Factory f) : ILifecycleUnit
        {
            private LifecycleOutcomeRow? staged; private CustomerRelationship? next; private bool acquired;
            public Task<LifecycleLockResult> AcquireAsync(byte[] bucket, CancellationToken ct) { f.Calls.Add("lock"); acquired = !f.Contend; return Task.FromResult(acquired ? LifecycleLockResult.Acquired : LifecycleLockResult.Contended); }
            public Task<LifecycleOutcomeRow?> FindAsync(byte[] scope, CancellationToken ct) { Assert.True(acquired); f.Calls.Add("find"); return Task.FromResult(f.Committed.SingleOrDefault(x => x.Scope.AsSpan().SequenceEqual(scope))); }
            public Task<LifecycleOutcome> StageAsync(CompanyId company, ActorId actor, LifecycleRequest request, DateTimeOffset at, CancellationToken ct)
            {
                Assert.True(acquired); f.Calls.Add("stage"); f.Stages++;
                if (company != f.Row.Company) return Task.FromResult(new LifecycleOutcome(LifecycleOutcomeCode.NotFound));
                if (request.ExpectedVersion.OpaqueValue != f.Version) return Task.FromResult(new LifecycleOutcome(LifecycleOutcomeCode.StaleConflict));
                if (request.Target == f.Row.State) return Task.FromResult(new LifecycleOutcome(LifecycleOutcomeCode.BusinessPrecondition));
                next = request.Target == CustomerRelationshipState.Inactive ? f.Row.Inactivate(actor, TimeProvider.System) : f.Row.Reactivate(actor, TimeProvider.System);
                return Task.FromResult(new LifecycleOutcome(LifecycleOutcomeCode.Success, new(next, new("v2"))));
            }
            public Task StoreAsync(byte[] scope, byte[] canonical, LifecycleOutcome outcome, ActorId actor, DateTimeOffset at, CancellationToken ct) { f.Calls.Add("store"); if (f.FailStore) throw new InvalidOperationException(); staged = new(scope, canonical, LifecycleOutcomeCodec.Encode(outcome), actor.Value, at); return Task.CompletedTask; }
            public Task CommitAsync(CancellationToken ct) { f.Calls.Add("commit"); Assert.NotNull(staged); Assert.NotNull(next); f.Committed.Add(staged); f.Row = next; f.Version = "v2"; f.Facts++; if (f.LoseResponse) throw new InvalidOperationException(); return Task.CompletedTask; }
            public ValueTask DisposeAsync() { f.Calls.Add("dispose"); return ValueTask.CompletedTask; }
        }
    }
    private static Task<LifecycleOutcome> Run(Factory f, string key = "key", LifecycleRequest? request = null, ActorId? actor = null) => new LifecycleOrchestrator(f, new ConstantHash()).ExecuteAsync(Company, actor ?? Actor, key, request ?? Request, TimeProvider.System, TestContext.Current.CancellationToken).AsTask();
    [Fact] public async Task ConcreteOrchestratorCommitsOnceAndReplaysOriginalSnapshot()
    {
        var f = new Factory(); var first = await Run(f); Assert.Equal(LifecycleOutcomeCode.Success, first.Code);
        Assert.Equal(new[] { "begin", "lock", "find", "stage", "store", "commit", "dispose" }, f.Calls);
        f.Row = f.Row.Reactivate(Actor, TimeProvider.System);
        var replay = await Run(f); Assert.True(replay.Replayed); Assert.Equal(CustomerRelationshipState.Inactive, replay.Result!.Relationship.State);
        Assert.Equal(1, f.Stages); Assert.Equal(1, f.Facts); Assert.Equal(Actor, Assert.Single(replay.Result.Relationship.History).Actor);
        Assert.Equal(LifecycleOutcomeCode.IdempotencyConflict, (await Run(f, request: Request with { ExpectedVersion = new("different") })).Code);
    }
    [Fact] public async Task CollidingScopesRemainDistinctAndContentionDoesNotClaimSameCommand()
    {
        var f = new Factory { Contend = true }; Assert.Equal(LifecycleOutcomeCode.Contention, (await Run(f)).Code); Assert.Equal(0, f.Stages);
        f.Contend = false; await Run(f); f.Row = f.Row.Reactivate(Actor, TimeProvider.System); f.Version = "v1";
        Assert.Equal(LifecycleOutcomeCode.Success, (await Run(f, key: "other")).Code); Assert.Equal(2, f.Committed.Count);
    }
    [Fact] public async Task FailureBeforeCommitDisposesAndLeavesNoEffects()
    {
        var f = new Factory { FailStore = true }; Assert.Equal(LifecycleOutcomeCode.TechnicalFailure, (await Run(f)).Code);
        Assert.Empty(f.Committed); Assert.Equal(0, f.Facts); Assert.Equal("dispose", f.Calls[^1]);
    }
    [Fact] public async Task CommitExceptionRecoversOrReturnsUnknownWithoutRestaging()
    {
        var f = new Factory { LoseResponse = true }; var recovered = await Run(f);
        Assert.True(recovered.Replayed); Assert.Equal(1, f.Stages); Assert.Equal(1, f.Facts); Assert.Equal(2, f.Begins);
        var unavailable = new Factory { LoseResponse = true, FailRecovery = true }; Assert.Equal(LifecycleOutcomeCode.UnknownOutcome, (await Run(unavailable)).Code); Assert.Equal(1, unavailable.Stages); Assert.Equal(1, unavailable.Facts);
    }
    [Fact] public async Task StaleVersionDoesNotStoreOrCommit()
    {
        var f = new Factory(); Assert.Equal(LifecycleOutcomeCode.StaleConflict, (await Run(f, request: Request with { ExpectedVersion = new("stale") })).Code);
        Assert.DoesNotContain("store", f.Calls); Assert.DoesNotContain("commit", f.Calls); Assert.Equal("dispose", f.Calls[^1]);
    }
}
