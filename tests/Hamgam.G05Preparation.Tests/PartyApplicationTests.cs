using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Xunit;

namespace Hamgam.G05Preparation.Tests;

public class PartyApplicationTests
{
    private static readonly CompanyId A = new("A"), B = new("B");
    private static readonly PartyReference Person = new PartyReference.Person(new PersonId("p"));
    private static readonly PartyReference Company = new PartyReference.Company(new CompanyId("p"));
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Accessor(IEffectiveContext? value) : IEffectiveContextAccessor { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult(value); }
    private sealed class Authorizer(bool allowed) : IPartyOperationAuthorizer { public ValueTask<bool> IsAllowedAsync(IEffectiveContext c, PartyOperation o, CancellationToken ct) => ValueTask.FromResult(allowed); }
    private sealed class References : IPartyReferenceReader
    {
        public HashSet<(CompanyId, PartyReference)> Available { get; } = [];
        public int Calls;
        public ValueTask<bool> IsAccessibleAsync(PartyReference p, CompanyId c, CancellationToken ct) { Interlocked.Increment(ref Calls); return ValueTask.FromResult(Available.Contains((c, p))); }
    }
    private sealed class Ids : ICustomerRelationshipIdGenerator { private int id; public CustomerRelationshipId NewId() => new(Interlocked.Increment(ref id).ToString("D4")); }
    private sealed class Store : ICustomerRelationshipStore
    {
        private readonly object gate = new();
        private readonly List<CustomerRelationship> rows = [];
        public int Calls; public bool ReturnWrongId;
        public int Count { get { lock (gate) return rows.Count; } }
        public void Seed(CustomerRelationship row) { lock (gate) rows.Add(row); }
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c, CustomerRelationshipId id, CancellationToken ct) { lock (gate) { Calls++; return ValueTask.FromResult(rows.SingleOrDefault(x => x.Company == c && (ReturnWrongId || x.Id == id))); } }
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c, PartyReference p, CancellationToken ct) { lock (gate) { Calls++; return ValueTask.FromResult(rows.SingleOrDefault(x => x.Company == c && x.Party == p)); } }
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c, CustomerRelationshipState? state, int limit, CancellationToken ct) { lock (gate) { Calls++; return ValueTask.FromResult<IReadOnlyList<CustomerRelationship>>(rows.Where(x => x.Company == c && (state is null || x.State == state)).OrderBy(x => x.Id.Value, StringComparer.Ordinal).Take(limit).ToArray()); } }
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship row, CancellationToken ct) { lock (gate) { Calls++; if (rows.Any(x => x.Company == row.Company && x.Party == row.Party)) return ValueTask.FromResult(CreateRelationshipStoreResult.DuplicatePair); if (rows.Any(x => x.Id == row.Id)) return ValueTask.FromResult(CreateRelationshipStoreResult.DuplicateId); rows.Add(row); return ValueTask.FromResult(CreateRelationshipStoreResult.Created); } }
    }
    private sealed class Fixture
    {
        public Store Store = new(); public References References = new(); public Ids Ids = new();
        public PartyApplicationService Service(CompanyId? company = null, bool allowed = true) => new(new Accessor(new Context(new ActorId("actor"), company ?? A)), new Authorizer(allowed), References, Store, Ids);
    }
    [Fact] public async Task ReadRejectsAnotherRelationshipReturnedByStore()
    {
        var f = new Fixture(); f.Store.Seed(new(new("actual"), Person, A)); f.Store.ReturnWrongId = true;
        var result = await f.Service().ReadAsync(new("requested"), TestContext.Current.CancellationToken);
        Assert.Equal(PartyResultCode.NotFound, result.Code); Assert.Null(result.Value);
    }
    [Fact] public async Task A01_A02_MissingContextPreventsAccess() { var f = new Fixture(); var s = new PartyApplicationService(new Accessor(null), new Authorizer(true), f.References, f.Store, f.Ids); Assert.Equal(PartyResultCode.ContextUnavailable, (await s.CreateAsync(Person, ct: TestContext.Current.CancellationToken)).Code); Assert.Equal(PartyResultCode.ContextUnavailable, (await s.ListAsync(1, ct: TestContext.Current.CancellationToken)).Code); Assert.Equal(0, f.Store.Calls); Assert.Equal(0, f.References.Calls); }
    [Fact] public async Task A03_DeniedOrMissingAuthorizerPreventsMutation() { var f = new Fixture(); Assert.Equal(PartyResultCode.Forbidden, (await f.Service(allowed:false).CreateAsync(Person, ct: TestContext.Current.CancellationToken)).Code); var s = new PartyApplicationService(new Accessor(new Context(new ActorId("a"), A)), null, f.References, f.Store, f.Ids); Assert.Equal(PartyResultCode.Forbidden, (await s.CreateAsync(Person, ct: TestContext.Current.CancellationToken)).Code); Assert.Equal(0, f.Store.Calls); Assert.Equal(0, f.References.Calls); }
    [Fact] public async Task A04_A05_TypedReferenceLookup() { var f = new Fixture(); f.References.Available.Add((A, Person)); f.References.Available.Add((A, Company)); Assert.Equal(Person, (await f.Service().LookupReferenceAsync(Person, ct: TestContext.Current.CancellationToken)).Value); Assert.Equal(Company, (await f.Service().LookupReferenceAsync(Company, ct: TestContext.Current.CancellationToken)).Value); }
    [Fact] public async Task A06_A11_A16_MissingAndWrongCompanyDoNotDiscloseOrMutate() { var f = new Fixture(); f.References.Available.Add((B, Person)); Assert.Equal(PartyResultCode.NotFound, (await f.Service().LookupReferenceAsync(Person, ct: TestContext.Current.CancellationToken)).Code); Assert.Equal(PartyResultCode.NotFound, (await f.Service().CreateAsync(Person, ct: TestContext.Current.CancellationToken)).Code); Assert.Equal(0, f.Store.Count); Assert.Equal(0, f.Store.Calls); }
    [Fact] public async Task A07_A08_A10_CreateAndDuplicatePreserveIdentity() { var f = new Fixture(); f.References.Available.Add((A, Person)); var s = f.Service(); var created = await s.CreateAsync(Person, ct: TestContext.Current.CancellationToken); Assert.Equal(CustomerRelationshipState.Active, created.Value!.State); Assert.Equal(Person, created.Value.Party); Assert.Equal(PartyResultCode.Duplicate, (await s.CreateAsync(Person, ct: TestContext.Current.CancellationToken)).Code); Assert.Equal(created.Value.Id, (await s.ReadAsync(created.Value.Id, ct: TestContext.Current.CancellationToken)).Value!.Id); Assert.Equal(1, f.Store.Count); }
    [Fact] public async Task A09_InactiveDuplicateIsRejected() { var f = new Fixture(); f.References.Available.Add((A, Person)); var row = new CustomerRelationship(new("old"), Person, A).Inactivate(new ActorId("actor"), TimeProvider.System); f.Store.Seed(row); Assert.Equal(PartyResultCode.Duplicate, (await f.Service().CreateAsync(Person, ct: TestContext.Current.CancellationToken)).Code); Assert.Equal(row.Id, (await f.Service().ReadAsync(row.Id, ct: TestContext.Current.CancellationToken)).Value!.Id); Assert.Equal(1, f.Store.Count); }
    [Fact] public async Task A12_A13_A14_A15_ScopedOrderedBoundedQueries() { var f = new Fixture(); f.Store.Seed(new(new("z"), Person, A)); f.Store.Seed(new(new("a"), Company, A)); f.Store.Seed(new(new("foreign"), Person, B)); var s = f.Service(); Assert.Equal(PartyResultCode.NotFound, (await s.ReadAsync(new("foreign"), ct: TestContext.Current.CancellationToken)).Code); var list = await s.ListAsync(1, ct: TestContext.Current.CancellationToken); Assert.Single(list.Value!); Assert.Equal("a", list.Value![0].Id.Value); Assert.Equal(new[] { "a", "z" }, (await s.ListAsync(10, ct: TestContext.Current.CancellationToken)).Value!.Select(x => x.Id.Value)); Assert.Equal(PartyResultCode.InvalidQuery, (await s.ListAsync(101, ct: TestContext.Current.CancellationToken)).Code); Assert.Empty((await s.ListAsync(10, CustomerRelationshipState.Inactive, ct: TestContext.Current.CancellationToken)).Value!); }
    [Fact] public async Task A17_ConcurrentFakeStoreHasAtMostOneWinner() { var f = new Fixture(); f.References.Available.Add((A, Person)); var s = f.Service(); var attempts = await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => Task.Run(async () => await s.CreateAsync(Person, ct: TestContext.Current.CancellationToken)))); Assert.Single(attempts, x => x.Code == PartyResultCode.Success); Assert.Equal(29, attempts.Count(x => x.Code == PartyResultCode.Duplicate)); Assert.Equal(1, f.Store.Count); }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingActorOrCompanyPreventsAccess(bool missingActor)
    {
        var f = new Fixture();
        var context = new Context(missingActor ? null! : new ActorId("actor"), missingActor ? A : null!);
        var service = new PartyApplicationService(new Accessor(context), new Authorizer(true), f.References, f.Store, f.Ids);
        Assert.Equal(PartyResultCode.ContextUnavailable, (await service.CreateAsync(Person, TestContext.Current.CancellationToken)).Code);
        Assert.Equal(0, f.Store.Calls); Assert.Equal(0, f.References.Calls);
    }
}
