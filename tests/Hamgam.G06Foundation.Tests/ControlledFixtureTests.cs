using Hamgam.Foundation.Contracts;
using Hamgam.G06Foundation.Tests.Fixtures;
using Hamgam.Inventory.Domain;
using Hamgam.Product.Domain;
using Microsoft.EntityFrameworkCore;
using Xunit;
using ProductEntity = Hamgam.Product.Domain.Product;

public sealed class ControlledFixtureTests
{
    private static readonly CompanyId Company = new("fixture-company"), Other = new("foreign-company");
    private static readonly UomId Each = new("fixture-each"), Kg = new("fixture-kg");
    private static ProductEntity Good(CompanyId? c = null) => new(new("fixture-good"), c ?? Company, ProductKind.Good);
    private static Warehouse Warehouse(CompanyId? c = null) => new(new("fixture-warehouse"), c ?? Company);
    private static ControlledFixtureRun Run(ProductEntity? p = null, Warehouse? w = null) => new(Company, [p ?? Good()], [w ?? Warehouse()], [Each, Kg], Each);
    private static FixtureRequest Request(decimal amount = 5, UomId? uom = null, string name = "test:sufficient") => new(name, new("fixture-good"), new("fixture-warehouse"), new Quantity(amount, uom ?? Each));

    [Fact] public async Task Good_and_existing_warehouse_form_a_valid_fixture()
    {
        var run = Run(); var handle = await run.SetupAsync(Request(), TestContext.Current.CancellationToken);
        Assert.Equal(new Quantity(5, Each), run.Read(handle));
        Assert.Equal("fixture-good", Assert.Single(run.Provenance).Good.Value);
        Assert.Equal("fixture-warehouse", run.Provenance[0].Warehouse.Value);
    }
    [Fact] public async Task Service_is_rejected_without_fixture_state_or_history()
    {
        var run = Run(new ProductEntity(new("fixture-good"), Company, ProductKind.Service));
        await Assert.ThrowsAsync<ArgumentException>(async () => await run.SetupAsync(Request(), TestContext.Current.CancellationToken));
        Assert.Empty(run.Provenance);
    }
    [Theory] [InlineData(true)] [InlineData(false)]
    public async Task Missing_good_or_warehouse_reference_is_rejected(bool missingGood)
    {
        var run = Run(); var request = Request();
        request = missingGood ? request with { Good = new ProductId("missing") } : request with { Warehouse = new WarehouseId("missing") };
        await Assert.ThrowsAsync<ArgumentException>(async () => await run.SetupAsync(request, TestContext.Current.CancellationToken));
        Assert.Empty(run.Provenance);
    }
    [Theory] [InlineData(true)] [InlineData(false)]
    public async Task Foreign_company_good_or_warehouse_is_rejected(bool foreignGood)
    {
        var run = Run(Good(foreignGood ? Other : Company), Warehouse(foreignGood ? Company : Other));
        await Assert.ThrowsAsync<ArgumentException>(async () => await run.SetupAsync(Request(), TestContext.Current.CancellationToken));
        Assert.Empty(run.Provenance);
    }
    [Theory] [InlineData("fixture-kg")] [InlineData("unknown")]
    public async Task Unsupported_or_incompatible_uom_is_rejected(string uom)
    {
        var run = Run();
        await Assert.ThrowsAsync<ArgumentException>(async () => await run.SetupAsync(Request(uom: new UomId(uom)), TestContext.Current.CancellationToken));
        Assert.Empty(run.Provenance);
    }
    [Fact] public void Missing_uom_is_not_a_valid_quantity()
    {
        Assert.Throws<ArgumentNullException>(() => new Quantity(1, null!));
        Assert.ThrowsAny<ArgumentException>(() => new UomId(" "));
    }
    [Fact] public async Task Negative_on_hand_is_rejected()
    {
        var run = Run();
        await Assert.ThrowsAsync<ArgumentException>(async () => await run.SetupAsync(Request(-1), TestContext.Current.CancellationToken));
        Assert.Empty(run.Provenance);
    }
    [Theory] [InlineData(0)] [InlineData(3)] [InlineData(10)]
    public async Task Zero_insufficient_and_sufficient_amounts_are_starting_values(int amount)
    {
        var run = Run(); var handle = await run.SetupAsync(Request(amount), TestContext.Current.CancellationToken);
        Assert.Equal(amount, run.Read(handle)!.Amount);
        // Comparing inputs is test data classification, not an operational availability/departure decision.
        Assert.Equal(amount >= 5, run.Read(handle)!.Amount >= 5);
    }
    [Fact] public async Task Repeated_setup_is_idempotent_and_changed_input_conflicts()
    {
        var run = Run(); var one = await run.SetupAsync(Request(), TestContext.Current.CancellationToken);
        Assert.Same(one, await run.SetupAsync(Request(), TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await run.SetupAsync(Request(9), TestContext.Current.CancellationToken));
        Assert.Equal(5, run.Read(one)!.Amount); Assert.Single(run.Provenance);
    }
    [Fact] public async Task Runs_and_scenarios_are_isolated_and_reset_cannot_cross_run()
    {
        var a = Run(); var b = Run(); var a1 = await a.SetupAsync(Request(), TestContext.Current.CancellationToken);
        var a2 = await a.SetupAsync(Request(3, name: "test:other"), TestContext.Current.CancellationToken);
        var b1 = await b.SetupAsync(Request(), TestContext.Current.CancellationToken);
        Assert.NotEqual(a.Environment, b.Environment); Assert.Null(b.Read(a1)); Assert.False(b.Reset(a1));
        Assert.True(a.Reset(a1)); Assert.False(a.Reset(a1)); Assert.Null(a.Read(a1));
        Assert.Equal(3, a.Read(a2)!.Amount); Assert.Equal(5, b.Read(b1)!.Amount);
        var replacement = await a.SetupAsync(Request(), TestContext.Current.CancellationToken);
        Assert.NotSame(a1, replacement); Assert.Equal(5, a.Read(replacement)!.Amount);
    }
    [Fact] public async Task Provenance_records_owners_configuration_and_reset_outside_business_history()
    {
        var run = Run(); var handle = await run.SetupAsync(Request(), TestContext.Current.CancellationToken);
        var p = Assert.Single(run.Provenance);
        Assert.Equal("G03-Controlled-Fixture-Plan-v0.1", p.PlanVersion); Assert.Equal("test:sufficient", p.Scenario);
        Assert.StartsWith("isolated-memory:", p.Environment); Assert.Equal(Company, p.Company); Assert.Equal(Each, p.Uom);
        Assert.Equal(5, p.InitialQuantity); Assert.Equal("Foundation", p.CompanyOwner); Assert.Equal("Product", p.GoodOwner);
        Assert.Contains("fixture catalog", p.UomOwner); Assert.Equal("Inventory", p.WarehouseOwner); Assert.Equal("Inventory", p.OnHandOwner);
        Assert.Contains("Optional", p.Cp01); Assert.Contains("Default", p.Cp02); Assert.Equal("Created", p.SetupResult);
        Assert.True(run.Reset(handle)); p = Assert.Single(run.Provenance); Assert.Equal("Reset", p.ResetResult); Assert.NotNull(p.ResetAt);
    }
    [Fact] public async Task Cancellation_and_bad_scenario_never_create_partial_state()
    {
        var run = Run(); using var c = new CancellationTokenSource(); c.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await run.SetupAsync(Request(), c.Token));
        await Assert.ThrowsAsync<ArgumentException>(async () => await run.SetupAsync(Request(name: "production"), TestContext.Current.CancellationToken));
        Assert.Empty(run.Provenance);
    }
    [Fact] public void Fixture_reference_adapters_cannot_write_owner_master_data()
    {
        var products = new ProductFixtureReader([Good()]); var warehouses = new WarehouseFixtureReader([Warehouse()]);
        Assert.Throws<NotSupportedException>(() => products.TryCreateAsync(Good(), TestContext.Current.CancellationToken));
        Assert.Throws<NotSupportedException>(() => warehouses.TryCreateAsync(Warehouse(), TestContext.Current.CancellationToken));
    }
    [Fact] public void Fixture_api_has_no_database_or_operational_history_dependency()
    {
        var types = new[] { typeof(ControlledFixtureRun), typeof(ProductFixtureReader), typeof(WarehouseFixtureReader), typeof(InventoryStartingState) };
        Assert.All(types, t => Assert.DoesNotContain(t.GetConstructors(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic).SelectMany(x => x.GetParameters()), p => typeof(DbContext).IsAssignableFrom(p.ParameterType)));
        Assert.DoesNotContain(typeof(ControlledFixtureRun).Assembly.GetReferencedAssemblies(), a => a.Name == "Hamgam.ApiHost");
        Assert.All(typeof(InventoryStartingState).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly), m => Assert.DoesNotContain(m.Name, new[] { "Receipt", "Adjustment", "Movement", "Reservation", "Departure" }));
    }
    [Fact] public void Fixture_assembly_is_excluded_from_production_references_and_host_guard_remains()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "HamgamERP.sln"))) root = root.Parent;
        Assert.NotNull(root);
        var host = File.ReadAllText(Path.Combine(root!.FullName, "src", "Host", "Hamgam.ApiHost", "Program.cs"));
        Assert.Contains("Status503ServiceUnavailable", host); Assert.DoesNotContain("ControlledFixture", host);
        foreach (var project in Directory.GetFiles(Path.Combine(root.FullName, "src"), "*.csproj", SearchOption.AllDirectories))
            Assert.DoesNotContain("Hamgam.G06Foundation.Tests", File.ReadAllText(project));
    }
}
