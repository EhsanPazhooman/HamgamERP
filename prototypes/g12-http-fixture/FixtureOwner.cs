using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Contracts;
using Hamgam.Inventory.Domain;
using Hamgam.Sales.Domain;

namespace Hamgam.G12HttpFixture;

// Controlled owner for this executable only. Its behavior is not a persistence, security,
// concurrency or idempotency implementation and does not approve any policy.
public sealed partial class FixtureOwner : IEffectiveContextAccessor, IPlanFulfillmentAuthorizer, IWarehouseStore, IPlanFulfillmentTransaction,
    IDepartureAuthorizer, IFulfillmentDestinationAuthority, IStockDepartureTransaction, IFulfillmentProgressAuthorizer, IFulfillmentProgressReader,
    IDeliveryAuthorizer, IHistoricalDestinationAuthority, IDeliveryTransaction, IDeliveryHistoryAuthorizer, IDeliveryHistoryReader
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    public static readonly CompanyId Company = new("fixture-company");
    public SalesOrderDraft? Sales { get; private set; }
    public CustomerOrder? Customer { get; private set; }
    public PlannedFulfillment? Plan { get; private set; }
    public FulfillmentVersion? PlanVersion { get; private set; }
    public decimal Departed { get; private set; }
    public decimal OnHand { get; private set; }
    private int version = 1;
    private readonly Dictionary<string, (string Request, DepartureResult Result)> departureOutcomes = new();
    private readonly Dictionary<string, (string Request, DeliveryResult Result)> deliveryOutcomes = new();
    public DeliveryResult? Delivered { get; private set; }
    public string? DocumentVersion { get; private set; }
    private readonly SemaphoreSlim gate = new(1, 1);
    public FixtureOwner()
    {
        var fixtureOnHand = Environment.GetEnvironmentVariable("HAMGAM_FIXTURE_ONHAND") ?? "10";
        if (!decimal.TryParse(fixtureOnHand, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out var onHand) || onHand < 0)
            throw new InvalidOperationException("Invalid test fixture on-hand value.");
        OnHand = onHand;
        if (Environment.GetEnvironmentVariable("HAMGAM_FIXTURE_UPSTREAM") != "1") {
            var co = new CustomerOrder(new("co-1"), Company, new("rel-1"), new("CO-1"))
                .AddLine(new(new("co-line"), new("good-1"), new(10, new("kg")))).Accept(new("fixture-actor"), DateTimeOffset.UnixEpoch);
            Customer = co; Sales = SalesOrderDraft.Derive(new("so-1"), Company, new("SO-1"), co,
            new Dictionary<CustomerOrderLineId, SalesOrderLineId> { [new("co-line")] = new("so-line") })
            .SetPrice(new("so-line"), new(10, new("IRR")))
            .Commit(new("fixture-actor"), DateTimeOffset.UnixEpoch,
                new(Company, new("rel-1"), true, true, [new CustomerOrderProductReference("good-1")],
                    new(CommittedPartyKind.Person, "fixture-person"), new Dictionary<CustomerOrderProductReference, CommittedProductKind> { [new("good-1")] = CommittedProductKind.Good })); }
    }
    public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("fixture-actor"), Company));
    public ValueTask<bool> CanPlanAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(context.Company == Company);
    public ValueTask<Warehouse?> FindAsync(CompanyId c, WarehouseId id, CancellationToken ct) => ValueTask.FromResult<Warehouse?>(c == Company && id.Value == "wh-1" ? new(id, Company) : null);
    public ValueTask<bool> TryCreateAsync(Warehouse w, CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<IReadOnlyList<Warehouse>> ListAsync(CompanyId c, WarehouseId? id, int limit, CancellationToken ct) => throw new NotSupportedException();
    public async ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company, ActorId actor, SalesOrderId source, SalesOrderVersion version,
        Func<SalesOrderDraft, PlanAllocation, CancellationToken, ValueTask<PlanFulfillmentResult>> decide, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            if (company != Company || Sales is null || source != Sales.Id) return new(PlanFulfillmentCode.NotFound);
            if (version.OpaqueValue != SalesVersion) return new(PlanFulfillmentCode.StaleConflict);
            if (Plan is not null) return new(PlanFulfillmentCode.BusinessPrecondition); // single-plan fixture, not a business policy
            if (Sales.Commitment is null || Sales.Lines.Count != 1) return new(PlanFulfillmentCode.BusinessPrecondition);
            var committedLine = Sales.Lines[0];
            var cap = new PlanningCapacity(Sales.Id.Value, committedLine.Id.Value, Company, true, true, committedLine.Quantity, new(Plan?.Lines.Sum(x => x.Quantity.Amount) ?? 0, committedLine.Quantity.Uom));
            var decision = await decide(Sales, new(new("ful-1"), new("FUL-1"), [cap]), ct);
            if (decision.Code != PlanFulfillmentCode.Success) return decision;
            Plan = decision.Fulfillment;
            PlanVersion = new("ful-v1");
            return decision with { Version = PlanVersion };
        }
        finally { gate.Release(); }
    }
    public ValueTask<bool> CanDepartAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(context.Company == Company);
    public ValueTask<bool> CanReadAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(context.Company == Company);
    public ValueTask<bool?> HasCompleteSnapshotAsync(CompanyId company, FulfillmentId fulfillment, CancellationToken ct) => ValueTask.FromResult<bool?>(company == Company && Plan?.Id == fulfillment ? true : null);
    public ValueTask<FulfillmentProgressFacts?> ReadAsync(CompanyId company, string salesOrderId, string salesOrderLineId, CancellationToken ct)
    {
        if (company != Company || Sales is null || Plan is null || salesOrderId != Sales.Id.Value || salesOrderLineId != "so-line") return ValueTask.FromResult<FulfillmentProgressFacts?>(null);
        var q = new UomId("kg");
        return ValueTask.FromResult<FulfillmentProgressFacts?>(new(Company, salesOrderId, salesOrderLineId, Sales.Lines[0].Quantity, new(Delivered is null ? 0 : Plan.Lines[0].Quantity.Amount,q), new(0,q),
            [new(Plan.Id, Plan.Lines[0].Id, Delivered is not null ? FulfillmentProgressState.Completed : Departed > 0 ? FulfillmentProgressState.InProgress : FulfillmentProgressState.Planned, Plan.Lines[0].Quantity, new(Departed,q))]));
    }
    public async ValueTask<DepartureResult> ExecuteAsync(CompanyId company, ActorId actor, FulfillmentId fulfillment, FulfillmentLineId line,
        FulfillmentVersion expectedVersion, string key, string warehouse, Quantity quantity, DateTimeOffset occurrence, IReadOnlyList<ReservationConsumption> mapping,
        Func<DepartureOwnerFacts, CancellationToken, ValueTask<DepartureResult>> decide, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            // A fixture-only partition; it is not an approved production scope or recovery protocol.
            var canonical = System.Text.Json.JsonSerializer.Serialize(new { company, actor, fulfillment, line, expectedVersion, warehouse, quantity, occurrence, mapping });
            if (departureOutcomes.TryGetValue(key, out var old)) return old.Request == canonical ? old.Result with { Replayed = true } : new(DepartureCode.IdempotencyConflict);
            if (company != Company || Plan is null || Plan.Id != fulfillment || Plan.Lines[0].Id != line) return new(DepartureCode.NotFound);
            if (expectedVersion != PlanVersion) return new(DepartureCode.StaleConflict);
            var q = new UomId("kg");
            var facts = new DepartureOwnerFacts(Company, Plan.Id, Plan.Lines[0].Id, "good-1", Plan.WarehouseId, Delivered is null,
                Plan.Lines[0].Quantity, new(Departed,q), new(OnHand,q), ReservationPolicy.Optional, [], new($"departure-{version}"));
            var decision = await decide(facts, ct);
            if (decision.Code != DepartureCode.Success) return decision;
            Departed += quantity.Amount; OnHand -= quantity.Amount; PlanVersion = new($"ful-v{++version}");
            var result = decision with { Version = PlanVersion }; departureOutcomes.Add(key, (canonical, result)); return result;
        }
        finally { gate.Release(); }
    }
    public ValueTask<bool> CanDeliverAsync(IEffectiveContext context, CancellationToken ct) => ValueTask.FromResult(context.Company == Company);
    public ValueTask<HistoricalDestinationSnapshot?> ReadVerifiedAsync(CompanyId company, FulfillmentId fulfillment, CancellationToken ct) =>
        ValueTask.FromResult<HistoricalDestinationSnapshot?>(company == Company && Plan?.Id == fulfillment ? new([1,2,3]) : null);
    public async ValueTask<DeliveryResult> ExecuteAsync(CompanyId company, ActorId actor, FulfillmentId fulfillment, FulfillmentVersion expectedVersion,
        string key, string receiver, DateTimeOffset occurrence, Func<DeliveryOwnerFacts, CancellationToken, ValueTask<DeliveryResult>> decide, CancellationToken ct)
    {
        await gate.WaitAsync(ct);
        try
        {
            var canonical = System.Text.Json.JsonSerializer.Serialize(new { company, actor, fulfillment, expectedVersion, receiver, occurrence });
            if (deliveryOutcomes.TryGetValue(key, out var old)) return old.Request == canonical ? old.Result with { Replayed = true } : new(DeliveryCode.IdempotencyConflict);
            if (company != Company || Plan is null || Plan.Id != fulfillment) return new(DeliveryCode.NotFound);
            if (expectedVersion != PlanVersion) return new(DeliveryCode.StaleConflict);
            var facts = new DeliveryOwnerFacts(Company, Plan.Id, Departed > 0 && Delivered is null, Delivered is not null,
                [new(Plan.Lines[0].Id, Plan.Lines[0].SalesOrderLineId, Plan.Lines[0].Quantity, new(Departed, new("kg")))],
                new("delivery-1"), new("document-1"), new("DOC-1"));
            var decision = await decide(facts, ct); if (decision.Code != DeliveryCode.Success) return decision;
            PlanVersion = new($"ful-v{++version}"); DocumentVersion = "doc-v1"; Delivered = decision with { Version = PlanVersion };
            deliveryOutcomes.Add(key, (canonical, Delivered)); return Delivered;
        }
        finally { gate.Release(); }
    }
    private DeliveryHistoryFacts? History => Delivered?.Delivery is { } delivery && Delivered.Document is { } document ? new(delivery,document) : null;
    public ValueTask<DeliveryHistoryFacts?> ByFulfillmentAsync(CompanyId c, FulfillmentId f, CancellationToken ct) => ValueTask.FromResult(c == Company && History?.Delivery.Fulfillment == f ? History : null);
    public ValueTask<DeliveryHistoryFacts?> ByDeliveryAsync(CompanyId c, DeliveryId id, CancellationToken ct) => ValueTask.FromResult(c == Company && History?.Delivery.Id == id ? History : null);
    public ValueTask<DeliveryHistoryFacts?> ByDocumentAsync(CompanyId c, DeliveryDocumentId id, CancellationToken ct) => ValueTask.FromResult(c == Company && History?.Document.Id == id ? History : null);
    public ValueTask<DeliveryHistoryFacts?> ByNumberAsync(CompanyId c, DeliveryDocumentNumber n, CancellationToken ct) => ValueTask.FromResult(c == Company && History?.Document.Number == n ? History : null);
}
