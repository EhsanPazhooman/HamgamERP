using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class LifecycleTests
{
    private static readonly CompanyId Company = new("company"), Foreign = new("foreign");
    private static readonly ActorId Actor = new("trusted");
    private static readonly CustomerRelationshipId Id = new("id");
    private static readonly PartyReference Party = new PartyReference.Person(new PersonId("person"));
    private static readonly DateTimeOffset Now = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Accessor(IEffectiveContext? context) : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult(context); }
    private sealed class Authorizer(bool allowed) : IPartyOperationAuthorizer { public ValueTask<bool> IsAllowedAsync(IEffectiveContext c, PartyOperation o, CancellationToken ct) => ValueTask.FromResult(allowed); }
    // Fake-only scope: company plus key. Request equality is typed, not a production canonical encoding.
    private sealed class Fake : IPartyLifecycleTransaction
    {
        private readonly object gate = new();
        private VersionedRelationship row = new(new CustomerRelationship(Id, Party, Company), new("0"));
        private readonly Dictionary<(CompanyId, string), (LifecycleRequest Request, LifecycleOutcome? Outcome)> keys = [];
        public bool FailBeforeCommit; public bool FailAfterCommit; public bool ReturnWrongId;
        public void Start(string key, LifecycleRequest request) { lock (gate) keys.Add((Company, key), (request, null)); }
        public ValueTask<VersionedRelationship?> ReadAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) { lock (gate) return ValueTask.FromResult<VersionedRelationship?>(row.Relationship.Company == c && (ReturnWrongId || row.Relationship.Id == id) ? row : null); }
        public ValueTask<LifecycleOutcome> ExecuteAsync(CompanyId c, ActorId actor, string key, LifecycleRequest request, TimeProvider clock, CancellationToken ct)
        {
            lock (gate)
            {
                if (keys.TryGetValue((c, key), out var prior)) return ValueTask.FromResult(prior.Request != request ? new LifecycleOutcome(LifecycleOutcomeCode.IdempotencyConflict) : prior.Outcome ?? new LifecycleOutcome(LifecycleOutcomeCode.InProgress));
                LifecycleOutcome outcome;
                if (row.Relationship.Company != c || row.Relationship.Id != request.Id) outcome = new(LifecycleOutcomeCode.NotFound);
                else if (row.Version != request.ExpectedVersion) outcome = new(LifecycleOutcomeCode.StaleConflict);
                else if (row.Relationship.State == request.Target) outcome = new(LifecycleOutcomeCode.BusinessPrecondition);
                else
                {
                    var next = request.Target == CustomerRelationshipState.Inactive ? row.Relationship.Inactivate(actor, clock) : row.Relationship.Reactivate(actor, clock);
                    var updated = new VersionedRelationship(next, new RelationshipVersion((int.Parse(row.Version.OpaqueValue) + 1).ToString()));
                    if (FailBeforeCommit) throw new InvalidOperationException("injected before commit");
                    row = updated;
                    outcome = new(LifecycleOutcomeCode.Success, updated);
                }
                keys.Add((c, key), (request, outcome));
                if (FailAfterCommit) { FailAfterCommit = false; throw new InvalidOperationException("injected lost response"); }
                return ValueTask.FromResult(outcome);
            }
        }
    }
    private sealed class Fixture
    {
        public Fake Store = new();
        public PartyLifecycleService Service(CompanyId? c = null, bool allowed = true, bool context = true) => new(new Accessor(context ? new Context(Actor, c ?? Company) : null), new Authorizer(allowed), Store, new Clock());
    }
    [Fact] public async Task EligibilityRejectsAnotherRelationshipReturnedByStore()
    {
        var f = new Fixture(); f.Store.ReturnWrongId = true;
        var result = await f.Service().EligibilityAsync(new("other"), TestContext.Current.CancellationToken);
        Assert.Equal(LifecycleResultCode.NotFound, result.Code); Assert.Null(result.Value);
    }
    [Fact] public async Task L01_L02_L03_L04_L19_L23_TransitionsPreserveIdentityParticipantsAndAttributedHistory()
    {
        var f = new Fixture(); var s = f.Service();
        var inactive = await s.InactivateAsync(Id, new("0"), "one", ct: TestContext.Current.CancellationToken);
        Assert.Equal(LifecycleResultCode.Success, inactive.Code); Assert.Equal(CustomerRelationshipState.Inactive, inactive.Value!.Relationship.State);
        var active = await s.ReactivateAsync(Id, inactive.Value.Version, "two", ct: TestContext.Current.CancellationToken);
        Assert.Equal(LifecycleResultCode.Success, active.Code); Assert.Equal(CustomerRelationshipState.Active, active.Value!.Relationship.State);
        Assert.Equal(Id, active.Value.Relationship.Id); Assert.Equal(Party, active.Value.Relationship.Party); Assert.Equal(Company, active.Value.Relationship.Company);
        Assert.Equal(2, active.Value.Relationship.History.Count); Assert.All(active.Value.Relationship.History, x => { Assert.Equal(Actor, x.Actor); Assert.Equal(Now, x.At); });
        Assert.Equal(CustomerRelationshipState.Inactive, active.Value.Relationship.History[0].State);
    }
    [Fact] public async Task L05_L06_L07_L08_L10_StateVersionAndKeyGuards()
    {
        var s = new Fixture().Service();
        Assert.Equal(LifecycleResultCode.InvalidInput, (await s.InactivateAsync(Id, null, "k", ct: TestContext.Current.CancellationToken)).Code);
        Assert.Equal(LifecycleResultCode.InvalidInput, (await s.InactivateAsync(Id, new("0"), null, ct: TestContext.Current.CancellationToken)).Code);
        Assert.Equal(LifecycleResultCode.BusinessPrecondition, (await s.ReactivateAsync(Id, new("0"), "a", ct: TestContext.Current.CancellationToken)).Code);
        Assert.Equal(LifecycleResultCode.Success, (await s.InactivateAsync(Id, new("0"), "b", ct: TestContext.Current.CancellationToken)).Code);
        Assert.Equal(LifecycleResultCode.StaleConflict, (await s.ReactivateAsync(Id, new("0"), "c", ct: TestContext.Current.CancellationToken)).Code);
        Assert.Equal(LifecycleResultCode.BusinessPrecondition, (await s.InactivateAsync(Id, new("1"), "d", ct: TestContext.Current.CancellationToken)).Code);
        Assert.Single((await s.EligibilityAsync(Id, ct: TestContext.Current.CancellationToken)).Value!.History);
    }
    [Fact] public async Task L09_CompetingTransitionsHaveOneWinner()
    {
        var s = new Fixture().Service();
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(async () => await s.InactivateAsync(Id, new("0"), i.ToString(), ct: TestContext.Current.CancellationToken))));
        Assert.Single(results, x => x.Code == LifecycleResultCode.Success); Assert.Equal(19, results.Count(x => x.Code == LifecycleResultCode.StaleConflict));
        Assert.Single((await s.EligibilityAsync(Id, ct: TestContext.Current.CancellationToken)).Value!.History);
    }
    [Fact] public async Task L11_L12_L13_L14_ReplayReturnsOriginalResultAndConflictsOnChangedRequest()
    {
        var s = new Fixture().Service(); var first = await s.InactivateAsync(Id, new("0"), "key", ct: TestContext.Current.CancellationToken);
        await s.ReactivateAsync(Id, new("1"), "other", ct: TestContext.Current.CancellationToken);
        var replay = await s.InactivateAsync(Id, new("0"), "key", ct: TestContext.Current.CancellationToken);
        Assert.Equal(first, replay); Assert.Equal(CustomerRelationshipState.Inactive, replay.Value!.Relationship.State);
        Assert.Equal(LifecycleResultCode.IdempotencyConflict, (await s.InactivateAsync(Id, new("2"), "key", ct: TestContext.Current.CancellationToken)).Code);
        Assert.Equal(2, (await s.EligibilityAsync(Id, ct: TestContext.Current.CancellationToken)).Value!.History.Count);
    }
    [Fact] public async Task L15_InProgressIsDistinct() { var f = new Fixture(); f.Store.Start("k", new(Id, CustomerRelationshipState.Inactive, new("0"))); Assert.Equal(LifecycleResultCode.InProgress, (await f.Service().InactivateAsync(Id, new("0"), "k", ct: TestContext.Current.CancellationToken)).Code); }
    [Fact] public async Task L16_L17_L18_AccessAndScopeDenyMutationAndReplay()
    {
        var f = new Fixture(); Assert.Equal(LifecycleResultCode.Unauthenticated, (await f.Service(context:false).InactivateAsync(Id, new("0"), "x", ct: TestContext.Current.CancellationToken)).Code);
        Assert.Equal(LifecycleResultCode.Unauthorized, (await f.Service(allowed:false).InactivateAsync(Id, new("0"), "x", ct: TestContext.Current.CancellationToken)).Code);
        Assert.Equal(LifecycleResultCode.NotFound, (await f.Service(Foreign).InactivateAsync(Id, new("0"), "x", ct: TestContext.Current.CancellationToken)).Code);
        Assert.Equal(LifecycleResultCode.NotFound, (await f.Service(Foreign).EligibilityAsync(Id, ct: TestContext.Current.CancellationToken)).Code);
        Assert.Empty((await f.Service().EligibilityAsync(Id, ct: TestContext.Current.CancellationToken)).Value!.History);
        await f.Service().InactivateAsync(Id, new("0"), "x", ct: TestContext.Current.CancellationToken);
        Assert.Equal(LifecycleResultCode.Unauthorized, (await f.Service(allowed:false).InactivateAsync(Id, new("0"), "x", ct: TestContext.Current.CancellationToken)).Code);
    }
    [Fact] public async Task L20_FailureBeforeCommitLeavesNoPartialFact() { var f = new Fixture(); f.Store.FailBeforeCommit = true; Assert.Equal(LifecycleResultCode.TechnicalFailure, (await f.Service().InactivateAsync(Id, new("0"), "k", ct: TestContext.Current.CancellationToken)).Code); var v = (await f.Service().EligibilityAsync(Id, ct: TestContext.Current.CancellationToken)).Value!; Assert.Equal(CustomerRelationshipState.Active, v.Current.Relationship.State); Assert.Empty(v.History); f.Store.FailBeforeCommit = false; Assert.Equal(LifecycleResultCode.Success, (await f.Service().InactivateAsync(Id, new("0"), "k", ct: TestContext.Current.CancellationToken)).Code); }
    [Fact] public async Task L21_L22_L24_EligibilityAndUnavailableOperationalHistory()
    {
        var s = new Fixture().Service(); var active = (await s.EligibilityAsync(Id, ct: TestContext.Current.CancellationToken)).Value!;
        Assert.True(active.CaptureOpenRequest && active.AcceptOrder && active.CreateCommitment && active.ExecuteExistingValidCommitment);
        Assert.StartsWith("Unavailable", active.OperationalHistoryCapability);
        await s.InactivateAsync(Id, new("0"), "k", ct: TestContext.Current.CancellationToken); var inactive = (await s.EligibilityAsync(Id, ct: TestContext.Current.CancellationToken)).Value!;
        Assert.True(inactive.CaptureOpenRequest); Assert.False(inactive.AcceptOrder); Assert.False(inactive.CreateCommitment); Assert.True(inactive.ExecuteExistingValidCommitment); Assert.Single(inactive.History);
    }
    [Fact] public async Task LostResponseIsUncertainUntilAuthorizedSameKeyReplay()
    {
        var f = new Fixture(); f.Store.FailAfterCommit = true; var s = f.Service();
        var unknown = await s.InactivateAsync(Id, new("0"), "k", TestContext.Current.CancellationToken);
        Assert.Equal(LifecycleResultCode.TechnicalFailure, unknown.Code); Assert.Null(unknown.Value);
        Assert.Equal(LifecycleResultCode.Unauthorized, (await f.Service(allowed:false).InactivateAsync(Id, new("0"), "k", TestContext.Current.CancellationToken)).Code);
        var recovered = await s.InactivateAsync(Id, new("0"), "k", TestContext.Current.CancellationToken);
        Assert.Equal(LifecycleResultCode.Success, recovered.Code); Assert.Equal(CustomerRelationshipState.Inactive, recovered.Value!.Relationship.State);
        Assert.Single((await s.EligibilityAsync(Id, TestContext.Current.CancellationToken)).Value!.History);
    }
}
