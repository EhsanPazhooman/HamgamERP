using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Inventory;

public sealed record DepartureProposal(string FulfillmentId,string LineId,string ExpectedVersion,string WarehouseId,Quantity Quantity,DateTimeOffset OccurredAt,IReadOnlyList<ReservationConsumption> Reservations);
public sealed record DepartureProposalResult(string Code,object? View=null);

// Both views share the same owner facts. The serializable transaction takes no business writes.
public sealed class SqlDepartureProposalReader(
    FulfillmentDbContext db, SqlFulfillmentPlanStore plans, SqlInventoryReservationCoverage coverage,
    SqlCheckpointReservationPolicy policies, ISalesTerminationCoverageReader terminations, ISalesDraftReferenceValidator references,
    IFulfillmentDestinationCompleteness destination, IEffectiveContextAccessor contexts, IStockDepartureHistoryAuthorizer readAuthorization,
    IReservationAuthorizer reservationAuthorization, ISalesDraftAuthorizer salesAuthorization, IDepartureAuthorizer departureAuthorization,
    TimeProvider? clock = null)
{
    private sealed record Blocker(string Code, string Message);
    private sealed record LineFacts(FulfillmentAllocation Line, Hamgam.Product.Domain.Product Product, decimal Departed, InventoryStockSituation? Stock,
        InventoryReservationView[] Reservations)
    {
        public decimal Remaining => Line.Quantity.Amount - Departed;
        public decimal Reserved => Reservations.Sum(x => x.Remaining.Amount);
    }

    public Task<DepartureProposalResult> ReadAsync(DepartureProposal proposal, CancellationToken ct = default)
    {
        if (proposal.Quantity is null || proposal.Reservations is null || string.IsNullOrWhiteSpace(proposal.ExpectedVersion) ||
            string.IsNullOrWhiteSpace(proposal.WarehouseId) || string.IsNullOrWhiteSpace(proposal.LineId))
            return Task.FromResult(new DepartureProposalResult("InvalidInput"));
        return ReadAsync(proposal.FulfillmentId, proposal, ct);
    }

    public Task<DepartureProposalResult> ReadWorkspaceAsync(string id, CancellationToken ct = default) => ReadAsync(id, null, ct);

    private async Task<DepartureProposalResult> ReadAsync(string id, DepartureProposal? proposal, CancellationToken ct)
    {
        try
        {
            var context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new("ContextUnavailable");
            if (!await readAuthorization.CanReadAsync(context, ct) || !await reservationAuthorization.CanReadAsync(context, ct) ||
                !await salesAuthorization.CanReadAsync(context, ct)) return new("Unauthorized");
            var owner = InternalIdentityKeyV1.Encode(context.Company.Value);
            var target = InternalIdentityKeyV1.Encode(id);
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var sql = tx.GetDbTransaction();
            var header = await db.Plans.AsNoTracking().SingleOrDefaultAsync(x => x.Company == owner && x.Id == target, ct);
            if (header is null) return new("NotFound");
            var source = InternalIdentityKeyV1.Decode(header.SalesOrderId);
            var snapshot = (await plans.ReadSourceSnapshotAsync(sql, context.Company, source, ct)).SingleOrDefault(x => x.Plan.Id.Value == id);
            if (snapshot is null) return new("NotFound");
            var plan = snapshot.Plan;
            if (!await coverage.IsAuthoritativeAsync(sql, context.Company, plan.Id, ct)) return new("TechnicalFailure");

            await using var sales = new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options);
            await sales.Database.UseTransactionAsync(sql, ct);
            var saved = await new SqlSalesDraftStore(sales, references).ReadSavedAsync(context.Company, new SalesOrderId(source), ct);
            var order = saved.Order;
            if (order?.Commitment is null || await terminations.ReadAsync(sql, order, ct) is null) return new("TechnicalFailure");
            var committed = order.Commitment.Lines;
            var policy = await policies.ReadAsync(sql, context.Company, ct);
            if (policy is null) return new("TechnicalFailure");

            await using var products = new ProductDbContext(new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer(sql.Connection!).Options);
            await products.Database.UseTransactionAsync(sql, ct);
            var productStore = new EfProductStore(products);
            await using var inventory = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(sql.Connection!).Options);
            await inventory.Database.UseTransactionAsync(sql, ct);
            var store = new SqlStockDepartureStore(inventory);
            var warehouse = await new EfWarehouseStore(inventory).FindAsync(context.Company, new WarehouseId(plan.WarehouseId), ct);
            var departures = await store.ReadFulfillmentHistoryAsync(sql, context.Company, id, ct);
            SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(plan, committed, departures);
            var registered = plan.Destination is not null && await destination.IsCompleteAsync(plan.Destination, ct) == true
                ? CheckpointDestinationSnapshot.ReadDisplayValue(plan.Destination) : null;

            var common = new List<Blocker>();
            if (order.Finalization is not null) common.Add(new("FinalSalesOrder","سفارش فروش نهایی است."));
            if (!await departureAuthorization.CanDepartAsync(context, ct)) common.Add(new("Unauthorized","مجوز ثبت خروج وجود ندارد."));
            if (snapshot.State is not (FulfillmentStoredState.Planned or FulfillmentStoredState.InProgress))
                common.Add(new("InvalidFulfillmentState","وضعیت فعلی اجرا اجازهٔ خروج نمی‌دهد."));
            if (registered is null) common.Add(new("DestinationUnavailable","پیش از اولین خروج، مقصد معتبر تحویل را ثبت کنید."));
            if (warehouse is null) common.Add(new("WarehouseUnavailable","انبار مبدأ قابل تأیید نیست."));

            var lines = new List<LineFacts>();
            var stockByProduct = new Dictionary<string, InventoryStockSituation?>();
            foreach (var line in plan.Lines.Where(x => proposal is null || x.Id.Value == proposal.LineId))
            {
                var committedLine = committed.SingleOrDefault(x => x.Id.Value == line.SalesOrderLineId);
                SqlFulfillmentDepartureCoordinator.ValidateCommittedLine(line, committedLine, null);
                var good = committedLine!.Product.Value;
                var product = await productStore.FindAsync(context.Company, new ProductId(good), ct);
                if (product?.Kind != ProductKind.Good) return new("TechnicalFailure");
                if (!stockByProduct.TryGetValue(good, out var stock))
                    stockByProduct[good] = stock = await store.ReadStockSituationAsync(sql, context.Company, plan.WarehouseId, good, ct);
                var relevant = stock?.Reservations.Where(x => x.Fulfillment == id && x.Line == line.Id.Value && x.Remaining.Amount > 0)
                    .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id, StringComparer.Ordinal).ToArray() ?? [];
                lines.Add(new(line, product, departures.Where(x => x.LineId == line.Id.Value).Sum(x => x.Quantity.Amount), stock, relevant));
            }

            object view;
            if (proposal is not null)
            {
                if (lines.Count != 1) return new("NotFound");
                view = Review(proposal, snapshot, lines[0], policy.Value, common);
            }
            else
            {
                var origin = order.Source is null ? null : await new SqlCustomerOrderReader(sales).FindByIdAsync(context.Company, order.Source, ct);
                view = new
                {
                    reference = new { companyId = context.Company.Value, objectType = "Fulfillment", id },
                    number = plan.BusinessNumber.Value, version = snapshot.Version, state = snapshot.State.ToString(),
                    salesOrderId = source, salesOrderNumber = order.BusinessNumber.Value, originNumber = origin?.BusinessNumber.Value,
                    hasOrigin = order.Source is not null, warehouseId = plan.WarehouseId, warehouseName = warehouse?.DisplayName,
                    destinationStatus = plan.Destination is null ? "Missing" : registered is null ? "Unavailable" : "Recorded",
                    destination = registered, recordedAt = plan.DestinationHistory.LastOrDefault()?.At,
                    policy = policy.ToString(), blockers = common,
                    lines = lines.Select(x => PresentLine(x, policy.Value, common.Count == 0)).ToArray(),
                    history = departures.Select(x => new
                    {
                        id = x.Id.Value, lineId = x.LineId, amount = Amount(x.Quantity.Amount), occurredAt = x.OccurredAt,
                        reserved = Amount(x.Consumption.Sum(reservation => reservation.Quantity.Amount))
                    }).ToArray()
                };
            }
            await tx.CommitAsync(ct);
            return new("Success", view);
        }
        catch (OperationCanceledException) { throw; }
        catch (ArgumentException) { return new("InvalidInput"); }
        catch (Exception) { return new("TechnicalFailure"); }
    }

    internal static decimal Maximum(ReservationPolicy policy, decimal remaining, decimal onHand, decimal totalReserved, decimal lineReserved)
    {
        var stockLimit = policy == ReservationPolicy.Required ? lineReserved : onHand - (totalReserved - lineReserved);
        return Math.Max(0, Math.Min(remaining, stockLimit));
    }

    private static object PresentLine(LineFacts facts, ReservationPolicy policy, bool eligible)
    {
        var stock = facts.Stock;
        var compatible = stock is not null && stock.OnHand.Uom == facts.Line.Quantity.Uom && facts.Reserved <= facts.Remaining;
        decimal? max = compatible ? Maximum(policy, facts.Remaining, stock!.OnHand.Amount, stock.ActiveReserved.Amount, facts.Reserved) : null;
        return new
        {
            id = facts.Line.Id.Value, productId = facts.Product.Id.Value, productName = facts.Product.DisplayName,
            allocated = Amount(facts.Line.Quantity.Amount), departed = Amount(facts.Departed), remaining = Amount(facts.Remaining),
            uom = facts.Line.Quantity.Uom.Value, onHand = compatible ? Amount(stock!.OnHand.Amount) : null,
            otherReserved = compatible ? Amount(stock!.ActiveReserved.Amount - facts.Reserved) : null,
            maximum = max is null ? null : Amount(eligible ? max.Value : 0), eligible = eligible && max > 0,
            reservations = compatible ? facts.Reservations.Select(x => new { x.Id, remaining = Amount(x.Remaining.Amount), x.CreatedAt }).ToArray() : []
        };
    }

    private object Review(DepartureProposal proposal, FulfillmentSourceSnapshot snapshot, LineFacts facts, ReservationPolicy policy, List<Blocker> blockers)
    {
        void Block(string code, string message) => blockers.Add(new(code, message));
        var quantity = proposal.Quantity.Amount;
        var stock = facts.Stock;
        var compatible = stock is not null && stock.OnHand.Uom == facts.Line.Quantity.Uom;
        if (snapshot.Version != proposal.ExpectedVersion) Block("StaleConflict", "نسخهٔ اجرا تغییر کرده است. اطلاعات را دوباره بخوانید.");
        if (snapshot.Plan.WarehouseId != proposal.WarehouseId) Block("WarehouseMismatch", "انبار مبدأ تغییر کرده است.");
        if (!DepartureOccurrence.IsValid(proposal.OccurredAt, clock ?? TimeProvider.System)) Block("InvalidOccurrence", "زمان وقوع معتبر است اگر در آینده نباشد.");
        if (proposal.Quantity.Uom != facts.Line.Quantity.Uom || quantity <= 0) Block("InvalidQuantity", "مقدار و واحد خروج معتبر نیست.");
        else if (quantity > facts.Remaining) Block("OverDeparture", "مقدار از باقیماندهٔ خروج بیشتر است.");
        if (!compatible) Block("StockUnavailable", "موجودی با واحد معتبر در دسترس نیست.");
        else if (quantity > stock!.OnHand.Amount) Block("InsufficientStock", "موجودی فیزیکی کافی نیست.");

        var mapping = proposal.Reservations;
        var validMapping = mapping.All(x => x is not null && x.Quantity.Amount > 0 && x.Quantity.Uom == facts.Line.Quantity.Uom &&
            facts.Reservations.Any(r => r.Id == x.ReservationId && r.Remaining.Amount >= x.Quantity.Amount)) &&
            mapping.Select(x => x.ReservationId).Distinct(StringComparer.Ordinal).Count() == mapping.Count;
        var consumed = validMapping ? mapping.Sum(x => x.Quantity.Amount) : 0;
        if (!validMapping || consumed > quantity) Block("InvalidReservationMapping", "مقدار مصرف رزرو معتبر نیست.");
        if (policy == ReservationPolicy.Required && consumed != quantity) Block("ReservationRequired", "پوشش کامل رزرو برای خروج لازم است.");
        if (validMapping && facts.Reserved - consumed > facts.Remaining - quantity)
            Block("LineReservationConflict", "برای حفظ ظرفیت رزرو این ردیف، مقدار مصرف رزرو را بررسی کنید.");
        if (validMapping && compatible && stock!.ActiveReserved.Amount - consumed > stock.OnHand.Amount - quantity)
            Block("StockReservationConflict", "خروج از مقدار آزاد و رزروهای قابل مصرف این ردیف بیشتر است.");

        var canProceed = blockers.Count == 0;
        return new
        {
            advisory = true, canProceed, versionMismatch = snapshot.Version != proposal.ExpectedVersion, currentVersion = snapshot.Version,
            fulfillmentId = proposal.FulfillmentId, lineId = proposal.LineId, salesOrderId = snapshot.Plan.SalesOrderId,
            salesOrderLineId = facts.Line.SalesOrderLineId, goodId = facts.Product.Id.Value, warehouseId = snapshot.Plan.WarehouseId,
            uom = facts.Line.Quantity.Uom.Value, allocated = Amount(facts.Line.Quantity.Amount), departed = Amount(facts.Departed),
            undeparted = Amount(facts.Remaining), onHand = compatible ? Amount(stock!.OnHand.Amount) : null,
            activeReserved = Amount(facts.Reserved), policy = policy.ToString(), blockers,
            expectedRemaining = canProceed ? Amount(facts.Remaining - quantity) : null,
            expectedOnHand = canProceed ? Amount(stock!.OnHand.Amount - quantity) : null,
            expectedState = canProceed ? "InProgress" : null, firstDeparture = snapshot.State == FulfillmentStoredState.Planned,
            reserved = canProceed ? Amount(consumed) : null, unreserved = canProceed ? Amount(quantity - consumed) : null
        };
    }

    internal static string Amount(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);
}
