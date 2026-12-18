using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Hamgam.Party.Contracts;
using Hamgam.Product.Domain;
using Hamgam.Product.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Fulfillment;

public sealed record DeliveryReview(string ExpectedVersion, string Receiver, DateTimeOffset OccurredAt);

public sealed class SqlSuccessfulDeliveryWorkspace(
    FulfillmentDbContext db, SqlFulfillmentPlanStore plans, ISalesDraftReferenceValidator references,
    ISalesTerminationCoverageReader terminations, SqlInventoryReservationCoverage coverage,
    IFulfillmentDestinationCompleteness destinations, IEffectiveContextAccessor? contexts,
    ISalesDraftAuthorizer? salesAuthorization, IStockDepartureHistoryAuthorizer? departureAuthorization,
    IDeliveryHistoryAuthorizer? historyAuthorization, IDeliveryAuthorizer? deliveryAuthorization,
    ICustomerRelationshipStore customers, TimeProvider? clock = null)
{
    public async Task<SqlFulfillmentProgressResult> ReadAsync(string id, DeliveryReview? review, CancellationToken ct)
    {
        try
        {
            var context = contexts is null ? null : await contexts.GetAsync(ct);
            if (context?.Company is null || context.Actor is null) return new("ContextUnavailable");
            if (salesAuthorization is null || departureAuthorization is null || historyAuthorization is null ||
                !await salesAuthorization.CanReadAsync(context, ct) || !await departureAuthorization.CanReadAsync(context, ct) ||
                !await historyAuthorization.CanReadAsync(context, ct)) return new("Unauthorized");
            var authorized = deliveryAuthorization is not null && await deliveryAuthorization.CanDeliverAsync(context, ct);
            if (review is not null && !authorized) return new("Unauthorized");
            if (review is not null && string.IsNullOrWhiteSpace(review.ExpectedVersion)) return new("InvalidInput");

            var company = context.Company;
            var owner = InternalIdentityKeyV1.Encode(company.Value);
            var target = InternalIdentityKeyV1.Encode(id);
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var sql = tx.GetDbTransaction();
            var header = await db.Plans.AsNoTracking().SingleOrDefaultAsync(x => x.Company == owner && x.Id == target, ct);
            if (header is null) return new("NotFound");
            var salesOrderId = InternalIdentityKeyV1.Decode(header.SalesOrderId);
            var siblings = await plans.ReadSourceSnapshotAsync(sql, company, salesOrderId, ct);
            var current = siblings.Single(x => x.Plan.Id.Value == id);
            var plan = current.Plan;
            if (review is not null && current.Version != review.ExpectedVersion) return new("StaleConflict");
            if (!await coverage.IsAuthoritativeAsync(sql, company, plan.Id, ct)) return new("TechnicalFailure");

            await using var sales = new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options);
            await sales.Database.UseTransactionAsync(sql, ct);
            var saved = await new SqlSalesDraftStore(sales, references).ReadSavedAsync(company, new SalesOrderId(salesOrderId), ct);
            var order = saved.Order;
            if (order?.Commitment is null) return new("TechnicalFailure");
            var terminated = await terminations.ReadAsync(sql, order, ct);
            if (terminated is null) return new("TechnicalFailure");
            var origin = order.Source is null ? null : await new SqlCustomerOrderReader(sales).FindByIdAsync(company, order.Source, ct);

            await using var inventory = new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(sql.Connection!).Options);
            await inventory.Database.UseTransactionAsync(sql, ct);
            var departures = await new SqlStockDepartureStore(inventory).ReadFulfillmentHistoryAsync(sql, company, id, ct);
            var warehouse = await new EfWarehouseStore(inventory).FindAsync(company, new WarehouseId(plan.WarehouseId), ct);
            var committed = order.Commitment.Lines;
            SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(plan, committed, departures);
            var lines = SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(company, plan, departures);
            var physicalComplete = DeliveryEligibility.IsFullyDeparted(lines.Select(x => new DeliveryLineInput(x.Id, x.Allocated, x.Departed)).ToArray());
            var destination = plan.Destination is not null && await destinations.IsCompleteAsync(plan.Destination, ct) == true
                ? CheckpointDestinationSnapshot.ReadDisplayValue(plan.Destination) : null;
            var recorded = current.Delivery;
            if ((current.State == FulfillmentStoredState.Completed) != (recorded is not null)) return new("TechnicalFailure");
            if (recorded is not null && (plan.Destination is null ||
                !StoredHistoricalDestinationAuthority.Capture(plan.Destination).Content.SequenceEqual(recorded.Delivery.Destination.Content)))
                return new("TechnicalFailure");

            var blockers = new[]
            {
                !authorized ? "Unauthorized" : null,
                current.State != FulfillmentStoredState.InProgress ? "NotInProgress" : null,
                !physicalComplete ? "DepartureIncomplete" : null,
                destination is null ? "DestinationUnavailable" : null,
                recorded is not null ? "AlreadyDelivered" : null,
                order.Finalization is not null ? "FinalSalesOrder" : null,
                review is not null && !DeliveryInput.ValidReceiver(review.Receiver) ? "InvalidReceiver" : null,
                review is not null && !DeliveryInput.ValidOccurrence(review.OccurredAt, clock ?? TimeProvider.System) ? "InvalidOccurrence" : null
            }.OfType<string>().ToArray();

            await using var products = new ProductDbContext(new DbContextOptionsBuilder<ProductDbContext>().UseSqlServer(sql.Connection!).Options);
            await products.Database.UseTransactionAsync(sql, ct);
            var productStore = new EfProductStore(products);
            var delivered = siblings.Where(x => x.Delivery is not null).SelectMany(x => x.Delivery!.Delivery.Lines).ToLookup(x => x.SalesOrderLineId);
            var effects = new System.Collections.Generic.List<object>();
            foreach (var line in lines)
            {
                var source = committed.Single(x => x.Id.Value == line.SalesOrderLineId);
                var product = await productStore.FindAsync(company, new ProductId(source.Product.Value), ct);
                var prior = delivered[line.SalesOrderLineId];
                if (!terminated.TryGetValue(line.SalesOrderLineId, out var term) || term.Uom != source.Quantity.Uom ||
                    prior.Any(x => x.Quantity.Uom != source.Quantity.Uom)) return new("TechnicalFailure");
                var fulfilled = prior.Sum(x => x.Quantity.Amount);
                var remaining = source.Quantity.Amount - fulfilled - term.Amount;
                var predicted = review is not null && blockers.Length == 0;
                if (remaining < 0 || (predicted && remaining < line.Allocated.Amount)) return new("TechnicalFailure");
                effects.Add(new
                {
                    id = line.Id.Value, productId = source.Product.Value, productName = product?.DisplayName,
                    uom = line.Allocated.Uom.Value, allocated = Amount(line.Allocated.Amount), departed = Amount(line.Departed.Amount),
                    undeparted = Amount(line.Allocated.Amount - line.Departed.Amount),
                    delivered = Amount(recorded?.Delivery.Lines.Single(x => x.LineId == line.Id).Quantity.Amount ?? 0),
                    fulfilled = Amount(fulfilled), remainingCommitment = Amount(remaining),
                    predictedFulfilled = predicted ? Amount(fulfilled + line.Allocated.Amount) : null,
                    predictedRemaining = predicted ? Amount(remaining - line.Allocated.Amount) : null
                });
            }
            await tx.CommitAsync(ct);
            var customer = await customers.FindByIdAsync(company, new(order.Relationship.Value), ct);
            return new("Success", new
            {
                reference = new { companyId = company.Value, objectType = "Fulfillment", id },
                number = plan.BusinessNumber.Value, version = current.Version, state = current.State.ToString(),
                salesOrder = new { companyId = company.Value, objectType = "SalesOrder", id = salesOrderId },
                salesOrderNumber = order.BusinessNumber.Value, originNumber = origin?.BusinessNumber.Value,
                hasOrigin = order.Source is not null, customerName = customer?.DisplayName, warehouseName = warehouse?.DisplayName,
                destinationStatus = plan.Destination is null ? "Missing" : destination is null ? "Unavailable" : "Recorded",
                destination, recordedAt = plan.DestinationHistory.LastOrDefault()?.At, protectedDestination = departures.Count > 0,
                blockers, lines = effects,
                outcome = recorded is null ? null : new
                {
                    delivery = new { companyId = company.Value, objectType = "Delivery", id = recorded.Delivery.Id.Value },
                    document = new { companyId = company.Value, objectType = "DeliveryDocument", id = recorded.Document.Id.Value },
                    documentNumber = recorded.Document.Number.Value, receiver = recorded.Delivery.Receiver,
                    actorId = recorded.Delivery.Actor.Value, occurredAt = recorded.Delivery.Occurrence
                },
                prediction = review is null || blockers.Length != 0 ? null : new { state = "Completed", documentCount = 1 }
            });
        }
        catch (OperationCanceledException) { throw; }
        catch (ArgumentException) { return new("InvalidInput"); }
        catch (Exception) { return new("TechnicalFailure"); }
    }

    private static string Amount(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);
}
