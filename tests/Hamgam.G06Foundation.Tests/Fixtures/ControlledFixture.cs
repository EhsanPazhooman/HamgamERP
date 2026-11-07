// Test-assembly-only, provider-free fixture support. No production project references this assembly.
using Hamgam.Foundation.Contracts;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Product.Contracts;
using Hamgam.Product.Domain;
using ProductEntity = Hamgam.Product.Domain.Product;

namespace Hamgam.G06Foundation.Tests.Fixtures;

// These adapters expose already supplied records; they cannot seed a persistent store.
internal sealed class ProductFixtureReader(IEnumerable<ProductEntity> existing) : IProductStore
{
    private readonly ProductEntity[] rows = existing.ToArray();
    public ValueTask<ProductEntity?> FindAsync(CompanyId c, ProductId id, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); return ValueTask.FromResult(rows.SingleOrDefault(x => x.Company == c && x.Id == id)); }
    public ValueTask<bool> TryCreateAsync(ProductEntity value, CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<IReadOnlyList<ProductEntity>> ListAsync(CompanyId c, ProductId? after, int limit, CancellationToken ct) => throw new NotSupportedException();
}
internal sealed class WarehouseFixtureReader(IEnumerable<Warehouse> existing) : IWarehouseStore
{
    private readonly Warehouse[] rows = existing.ToArray();
    public ValueTask<Warehouse?> FindAsync(CompanyId c, WarehouseId id, CancellationToken ct)
    { ct.ThrowIfCancellationRequested(); return ValueTask.FromResult(rows.SingleOrDefault(x => x.Company == c && x.Id == id)); }
    public ValueTask<bool> TryCreateAsync(Warehouse value, CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId c, WarehouseId? after, int limit, CancellationToken ct) => throw new NotSupportedException();
}

// A scenario-local declaration, not an approved Product master-data association or conversion rule.
internal sealed class FixtureUomCatalog(IEnumerable<UomId> known, UomId scenarioUom)
{
    private readonly HashSet<UomId> known = new(known);
    internal bool Allows(UomId uom) => known.Contains(uom) && scenarioUom == uom;
}

internal sealed record FixtureRequest(string Scenario, ProductId Good, WarehouseId Warehouse, Quantity OnHand);
internal sealed record FixtureProvenance(string PlanVersion, string Scenario, string Environment, CompanyId Company,
    ProductId Good, UomId Uom, WarehouseId Warehouse, decimal InitialQuantity,
    string CompanyOwner, string GoodOwner, string UomOwner, string WarehouseOwner, string OnHandOwner,
    string Cp01, string Cp02, DateTimeOffset SetupAt, string SetupResult, DateTimeOffset? ResetAt, string? ResetResult);

// Identity is an object capability scoped to one in-memory run, never a database name or credential.
internal sealed class ScenarioHandle
{
    internal ScenarioHandle(string scenario) => Scenario = scenario;
    internal string Scenario { get; }
}

// Inventory test-only adapter owns its in-memory quantitative starting condition; no transaction facts exist.
internal sealed class InventoryStartingState
{
    private readonly Dictionary<ScenarioHandle, Quantity> quantities = new(ReferenceEqualityComparer.Instance);
    internal void Write(ScenarioHandle handle, CompanyId company, ProductEntity good, Warehouse warehouse,
        Quantity quantity, FixtureUomCatalog uoms)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        if (good.Company != company || warehouse.Company != company || good.Kind != ProductKind.Good)
            throw new ArgumentException("Fixture references are not a same-Company Good and Warehouse.");
        if (quantity.Amount < 0 || !uoms.Allows(quantity.Uom)) throw new ArgumentException("Invalid fixture quantity or UoM.");
        quantities.Add(handle, quantity);
    }
    internal Quantity? Read(ScenarioHandle handle) => quantities.GetValueOrDefault(handle);
    internal bool Reset(ScenarioHandle handle) => quantities.Remove(handle);
}

// This coordinator contains no owner persistence or SQL. Every instance owns a new isolated memory run.
internal sealed class ControlledFixtureRun
{
    private readonly CompanyId company;
    private readonly IProductStore products;
    private readonly IWarehouseStore warehouses;
    private readonly FixtureUomCatalog uoms;
    private readonly InventoryStartingState inventory = new();
    private readonly Dictionary<string, (ScenarioHandle Handle, FixtureRequest Request)> scenarios = new(StringComparer.Ordinal);
    private readonly List<FixtureProvenance> provenance = [];
    private readonly SemaphoreSlim gate = new(1, 1);
    internal string Environment { get; } = "isolated-memory:" + Guid.NewGuid().ToString("N");
    internal IReadOnlyList<FixtureProvenance> Provenance
    {
        get { gate.Wait(); try { return provenance.ToArray(); } finally { gate.Release(); } }
    }

    internal ControlledFixtureRun(CompanyId company, IEnumerable<ProductEntity> existingProducts,
        IEnumerable<Warehouse> existingWarehouses, IEnumerable<UomId> knownUoms, UomId scenarioUom)
    {
        this.company = company ?? throw new ArgumentNullException(nameof(company));
        products = new ProductFixtureReader(existingProducts ?? throw new ArgumentNullException(nameof(existingProducts)));
        warehouses = new WarehouseFixtureReader(existingWarehouses ?? throw new ArgumentNullException(nameof(existingWarehouses)));
        uoms = new FixtureUomCatalog(knownUoms ?? throw new ArgumentNullException(nameof(knownUoms)), scenarioUom ?? throw new ArgumentNullException(nameof(scenarioUom)));
    }

    internal async ValueTask<ScenarioHandle> SetupAsync(FixtureRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (string.IsNullOrWhiteSpace(request.Scenario) || !request.Scenario.StartsWith("test:", StringComparison.Ordinal) || request.Scenario.Length > 128)
            throw new ArgumentException("Scenario must use a bounded test: key.");
        ArgumentNullException.ThrowIfNull(request.Good); ArgumentNullException.ThrowIfNull(request.Warehouse); ArgumentNullException.ThrowIfNull(request.OnHand);
        await gate.WaitAsync(ct);
        try
        {
            if (scenarios.TryGetValue(request.Scenario, out var previous))
                return previous.Request == request ? previous.Handle : throw new InvalidOperationException("Scenario already has different inputs.");
            var good = await products.FindAsync(company, request.Good, ct);
            var warehouse = await warehouses.FindAsync(company, request.Warehouse, ct);
            if (good is null || good.Id != request.Good || warehouse is null || warehouse.Id != request.Warehouse)
                throw new ArgumentException("Fixture reference unavailable in this Company.");
            ct.ThrowIfCancellationRequested();
            var handle = new ScenarioHandle(request.Scenario);
            inventory.Write(handle, company, good, warehouse, request.OnHand, uoms);
            scenarios.Add(request.Scenario, (handle, request));
            provenance.Add(new("G03-Controlled-Fixture-Plan-v0.1", request.Scenario, Environment, company,
                good.Id, request.OnHand.Uom, warehouse.Id, request.OnHand.Amount,
                "Foundation", "Product", "Scenario fixture catalog (association undecided)", "Inventory", "Inventory",
                "Optional (scenario declaration)", "Default: no action approval (scenario declaration)",
                DateTimeOffset.UtcNow, "Created", null, null));
            return handle;
        }
        finally { gate.Release(); }
    }

    internal Quantity? Read(ScenarioHandle handle)
    {
        ArgumentNullException.ThrowIfNull(handle);
        gate.Wait();
        try { return scenarios.TryGetValue(handle.Scenario, out var item) && ReferenceEquals(item.Handle, handle) ? inventory.Read(handle) : null; }
        finally { gate.Release(); }
    }
    internal bool Reset(ScenarioHandle handle)
    {
        ArgumentNullException.ThrowIfNull(handle);
        gate.Wait();
        try
        {
            if (!scenarios.TryGetValue(handle.Scenario, out var item) || !ReferenceEquals(item.Handle, handle)) return false;
            if (!inventory.Reset(handle)) throw new InvalidOperationException("Fixture state is missing; reset stopped.");
            scenarios.Remove(handle.Scenario);
            var index = provenance.FindLastIndex(x => x.Scenario == handle.Scenario && x.ResetAt is null);
            provenance[index] = provenance[index] with { ResetAt = DateTimeOffset.UtcNow, ResetResult = "Reset" };
            return true;
        }
        finally { gate.Release(); }
    }
}
