using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class PreparationTests
{
    private static readonly CompanyId Company = new("c");
    private static readonly PartyReference Party = new PartyReference.Person(new PersonId("p"));
    private static readonly ActorId Actor = new("a");
    private static CustomerRelationship New() => new(new("r"), Party, Company);
    private sealed class Clock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow() => now; }
    private static readonly DateTimeOffset First = new(2024, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact] public void G05_T01_IdentitiesAndVariants()
    {
        Assert.Throws<ArgumentException>(() => new PersonId(" "));
        Assert.Throws<ArgumentException>(() => new CompanyId(""));
        Assert.Throws<ArgumentException>(() => new ActorId(" "));
        Assert.Throws<ArgumentException>(() => new CurrencyId(""));
        Assert.Throws<ArgumentException>(() => new UomId(" "));
        Assert.Throws<ArgumentException>(() => new CustomerRelationshipId(""));
        Assert.Equal(new PersonId("p"), new PersonId("p"));
        Assert.NotEqual(new PersonId("p"), new PersonId("P"));
        Assert.NotEqual<PartyReference>(new PartyReference.Person(new("x")), new PartyReference.Company(new("x")));
    }
    [Fact] public void G05_T02_NewIsActive() => Assert.Equal(CustomerRelationshipState.Active, New().State);

    // Provisional single-process fake: this does not establish atomic or global uniqueness.
    private sealed class ReferenceStore
    {
        private readonly List<CustomerRelationship> items = [];
        public void Add(CustomerRelationship relationship)
        {
            if (items.Any(x => x.Party == relationship.Party && x.Company == relationship.Company)) throw new InvalidOperationException();
            items.Add(relationship);
        }
    }
    [Fact] public void G05_T03_FakeDetectsActiveAndInactiveDuplicates()
    {
        foreach (var existing in new[] { New(), New().Inactivate(Actor, new Clock(First)) })
        {
            var store = new ReferenceStore(); store.Add(existing);
            Assert.Throws<InvalidOperationException>(() => store.Add(new CustomerRelationship(new("other"), Party, Company)));
        }
    }
    [Fact] public void G05_T04_IdentityAndParticipantsSurviveTransitions()
    {
        var original = New(); var inactive = original.Inactivate(Actor, new Clock(First));
        var active = inactive.Reactivate(Actor, new Clock(First.AddMinutes(1)));
        Assert.Equal(original.Id, active.Id); Assert.Equal(original.Party, active.Party); Assert.Equal(original.Company, active.Company);
        Assert.Equal(CustomerRelationshipState.Active, active.State);
    }
    [Fact] public void G05_T05_RepeatedTransitionsFail()
    {
        var active = New(); var clock = new Clock(First);
        Assert.Throws<InvalidOperationException>(() => active.Reactivate(Actor, clock));
        Assert.Empty(active.History);
        var inactive = active.Inactivate(Actor, clock);
        Assert.Throws<InvalidOperationException>(() => inactive.Inactivate(Actor, clock));
        Assert.Single(inactive.History);
        Assert.Equal(new LifecycleChange(CustomerRelationshipState.Inactive, Actor, First), inactive.History[0]);
    }
    [Fact] public void G05_T06_ChangesRetainFacts()
    {
        var inactive = New().Inactivate(Actor, new Clock(First));
        var second = new ActorId("b"); var active = inactive.Reactivate(second, new Clock(First.AddMinutes(1)));
        Assert.Single(inactive.History); Assert.Equal(2, active.History.Count);
        Assert.Equal(new LifecycleChange(CustomerRelationshipState.Inactive, Actor, First), active.History[0]);
        Assert.Equal(new LifecycleChange(CustomerRelationshipState.Active, second, First.AddMinutes(1)), active.History[1]);
    }
    [Fact] public void G05_T07_InactiveEligibility()
    {
        var inactive = New().Inactivate(Actor, new Clock(First));
        Assert.False(inactive.CanAcceptNewOrder); Assert.False(inactive.CanCreateEffectiveCommitment); Assert.True(inactive.CanCaptureOpenOrder);
    }
    // Contract observation only: no commitment or execution model exists in this batch.
    [Fact] public void G05_T08_PriorSnapshotIsUnaffected()
    {
        var prior = New(); var inactive = prior.Inactivate(Actor, new Clock(First));
        Assert.True(prior.CanCreateEffectiveCommitment); Assert.False(inactive.CanCreateEffectiveCommitment);
        Assert.Empty(prior.History);
    }
    private sealed record TestContext(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Reader : IPartyReferenceReader
    {
        public ValueTask<bool> IsAccessibleAsync(PartyReference party, CompanyId company, CancellationToken cancellationToken) =>
            ValueTask.FromResult(party == Party && company == Company);
    }
    // Provisional application boundary assumption, not a production authentication provider.
    private static async Task<bool> TestBoundary(IEffectiveContext? context, PartyReference party, IPartyReferenceReader reader) =>
        context is not null && await reader.IsAccessibleAsync(party, context.Company, CancellationToken.None);
    [Fact] public async Task G05_T09_FakeScopeAndMissingContext()
    {
        var reader = new Reader();
        Assert.False(await TestBoundary(null, Party, reader));
        Assert.False(await TestBoundary(new TestContext(Actor, new("other")), Party, reader));
        Assert.False(await TestBoundary(new TestContext(Actor, Company), new PartyReference.Person(new("missing")), reader));
        Assert.True(await TestBoundary(new TestContext(Actor, Company), Party, reader));
    }
    [Fact] public void G05_T10_ValuesKeepTheirUnits()
    {
        Assert.NotEqual(new Quantity(1, new("kg")), new Quantity(1, new("g")));
        Assert.NotEqual(new MonetaryAmount(1, new("USD")), new MonetaryAmount(1, new("IRR")));
        Assert.Equal(-1, new Quantity(-1, new("kg")).Amount);
    }
    [Fact] public void G05_T11_SolutionAndHostBoundaries()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "HamgamERP.sln"))) root = root.Parent;
        Assert.NotNull(root);
        var solution = File.ReadAllText(Path.Combine(root.FullName, "HamgamERP.sln"));
        Assert.Equal(11, solution.Split('\n').Count(x => x.StartsWith("Project(\"", StringComparison.Ordinal)));
        Assert.DoesNotContain("Hamgam.G05Preparation.Tests", solution);
        Assert.Contains("Hamgam.G08Foundation.Tests", solution);
        Assert.Contains("Hamgam.G09Foundation.Tests", solution);
        var host = File.ReadAllText(Path.Combine(root.FullName, "src", "Host", "Hamgam.ApiHost", "Program.cs"));
        Assert.Contains("StatusCodes.Status503ServiceUnavailable", host);
    }
}
