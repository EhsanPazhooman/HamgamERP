using Hamgam.Application.Foundation;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.G06Foundation.Tests.Fixtures;
using Hamgam.Inventory.Domain;
using Hamgam.Party.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using Xunit;
using ProductEntity = Hamgam.Product.Domain.Product;

public sealed class ConvergenceTests
{
    private static readonly CompanyId Company = new("test-company");
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access : IEffectiveContextAccessor
    { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"), Company)); }
    private sealed class Authorization(bool allow) : IMasterDataAuthorizer
    { public ValueTask<bool> IsAllowedAsync(IEffectiveContext c, MasterOperation operation, CancellationToken ct) => ValueTask.FromResult(allow); }
    private sealed class FaultyStore : IProductStore, IProductIdGenerator
    {
        public int Writes;
        public ProductId NewId() => new("id");
        public ValueTask<bool> TryCreateAsync(ProductEntity p, CancellationToken ct) { Writes++; return ValueTask.FromResult(true); }
        public ValueTask<ProductEntity?> FindAsync(CompanyId c, ProductId id, CancellationToken ct) => ValueTask.FromResult<ProductEntity?>(null);
        public ValueTask<IReadOnlyList<ProductEntity>> ListAsync(CompanyId c, ProductId? after, int limit, CancellationToken ct) =>
            ValueTask.FromResult<IReadOnlyList<ProductEntity>>([new(new("z"), c, ProductKind.Good), new(new("a"), c, ProductKind.Good)]);
    }
    [Fact] public async Task Invalid_kind_returns_invalid_input_after_authorization_without_write()
    {
        var store = new FaultyStore(); var ct = TestContext.Current.CancellationToken;
        Assert.Equal(MasterResultCode.InvalidInput, (await new ProductApplicationService(new Access(), new Authorization(true), store, store).CreateAsync((ProductKind)999, ct)).Code);
        Assert.Equal(MasterResultCode.Forbidden, (await new ProductApplicationService(new Access(), new Authorization(false), store, store).CreateAsync((ProductKind)999, ct)).Code);
        Assert.Equal(0, store.Writes);
    }
    [Fact] public async Task Unordered_store_window_fails_instead_of_hiding_missing_items()
    {
        var store = new FaultyStore();
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await new ProductApplicationService(new Access(), new Authorization(true), store, store).PageAsync(1, ct: TestContext.Current.CancellationToken));
    }
    [Fact] public async Task Concurrent_identical_setups_share_one_result_and_reset_once()
    {
        var uom = new UomId("unit"); var good = new ProductEntity(new("good"), Company, ProductKind.Good); var warehouse = new Warehouse(new("warehouse"), Company);
        var run = new ControlledFixtureRun(Company, [good], [warehouse], [uom], uom);
        var request = new FixtureRequest("test:race", good.Id, warehouse.Id, new Quantity(4, uom));
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var jobs = Enumerable.Range(0, 16).Select(_ => Task.Run(async () => { await start.Task; return await run.SetupAsync(request, TestContext.Current.CancellationToken); })).ToArray();
        start.SetResult(); var handles = await Task.WhenAll(jobs);
        Assert.All(handles, h => Assert.Same(handles[0], h)); Assert.Single(run.Provenance);
        var resetStart = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resets = Enumerable.Range(0, 16).Select(_ => Task.Run(async () => { await resetStart.Task; return run.Reset(handles[0]); })).ToArray();
        resetStart.SetResult(); var results = await Task.WhenAll(resets);
        Assert.Single(results, x => x); Assert.Null(run.Read(handles[0])); Assert.Equal("Reset", Assert.Single(run.Provenance).ResetResult);
    }
    [Fact] public async Task Failed_setup_can_be_retried_and_reset_with_a_forged_handle_fails()
    {
        var uom = new UomId("unit"); var good = new ProductEntity(new("good"), Company, ProductKind.Good); var warehouse = new Warehouse(new("warehouse"), Company);
        var run = new ControlledFixtureRun(Company, [good], [warehouse], [uom], uom);
        var valid = new FixtureRequest("test:recover", good.Id, warehouse.Id, new Quantity(2, uom));
        await Assert.ThrowsAsync<ArgumentException>(async () => await run.SetupAsync(valid with { OnHand = new Quantity(-1, uom) }, TestContext.Current.CancellationToken));
        var handle = await run.SetupAsync(valid, TestContext.Current.CancellationToken);
        Assert.False(run.Reset(new ScenarioHandle("test:recover"))); Assert.Equal(2, run.Read(handle)!.Amount);
        Assert.True(run.Reset(handle)); Assert.Equal("Reset", Assert.Single(run.Provenance).ResetResult);
    }
    [Fact] public void G05_relationship_variants_reuse_party_owned_semantics_without_bootstrap()
    {
        var party = new PartyReference.Person(new PersonId("fixture-person"));
        var active = new CustomerRelationship(new("relationship"), party, Company);
        var inactive = active.Inactivate(new ActorId("fixture-actor"), TimeProvider.System);
        Assert.Equal(Company, active.Company); Assert.Equal(party, inactive.Party);
        Assert.True(active.CanAcceptNewOrder); Assert.False(inactive.CanAcceptNewOrder);
        Assert.True(inactive.CanCaptureOpenOrder); Assert.Single(inactive.History);
    }
}
