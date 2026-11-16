using System.Globalization;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Domain;
using Microsoft.AspNetCore.Mvc;

namespace Hamgam.G12HttpFixture;

public sealed record QuantityInput(string? Amount, string? Uom);
public sealed record PlanLineInput(string? LineId, string? SalesOrderLineId, QuantityInput? Quantity);
public sealed record PlanInput(string? SalesOrderId, string? WarehouseId, PlanLineInput[]? Lines);
public sealed record ReservationInput(string? ReservationId, QuantityInput? Quantity);
public sealed record DepartureInput(string? LineId, string? WarehouseId, QuantityInput? Quantity, DateTimeOffset? OccurredAt, ReservationInput[]? Reservations);
public sealed record DeliveryInput(string? Receiver, DateTimeOffset? OccurredAt);
public sealed record PriceInput(string? LineId, string? Amount, string? Currency);
public sealed record CreateCustomerInput(string? RelationshipId);
public sealed record AddCustomerLineInput(string? LineId, string? ProductId, QuantityInput? Quantity);

// Candidate wire adapter only. All business validation remains in PlanFulfillment and owners.
[Route("candidate")]
public sealed class CandidateController(FixtureOwner owner) : ControllerBase
{
    private static object Ref(string type, string id) => new { companyId = FixtureOwner.Company.Value, objectType = type, id };
    private static object Quantity(Quantity q) => new { amount = q.Amount.ToString(CultureInfo.InvariantCulture), uom = q.Uom.Value };
    private ObjectResult Failure(int status, string code) => StatusCode(status, new { code, message = "TEST-ONLY candidate failure" });
    private static object PlanView(PlannedFulfillment p, FulfillmentVersion version, string state) => new
    {
        @ref = Ref("Fulfillment", p.Id.Value), version = version.OpaqueValue,
        facts = new { businessNumber = p.BusinessNumber.Value, salesOrder = Ref("SalesOrder", p.SalesOrderId), state, warehouseId = p.WarehouseId,
            lines = p.Lines.Select(l => new { lineId = l.Id.Value, salesOrderLineId = l.SalesOrderLineId, quantity = Quantity(l.Quantity) }).ToArray() }
    };
    [HttpGet("/_fixture/state")]
    public IActionResult FixtureState() => Ok(new { companyId = FixtureOwner.Company.Value, onHand = owner.OnHand.ToString(CultureInfo.InvariantCulture), departed = owner.Departed.ToString(CultureInfo.InvariantCulture), destinationReady = true,
        hasPlan = owner.Plan is not null, deliveryCount = owner.Delivered is null ? 0 : 1, documentCount = owner.Delivered?.Document is null ? 0 : 1 });
    private static object CustomerView(Hamgam.Sales.Domain.CustomerOrder c, string version) => new { @ref=Ref("CustomerOrder", c.Id.Value), version, facts=new { businessNumber=c.BusinessNumber.Value, relationship=Ref("CustomerRelationship", c.Relationship.Value), state=c.State.ToString(), lines=c.Lines.Select(l=>new { lineId=l.Id.Value, productId=l.Product.Value, quantity=Quantity(l.Quantity) }).ToArray() } };
    [HttpPost("customer-orders")]
    public async Task<IActionResult> CreateCustomer([FromBody] CreateCustomerInput? input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input?.RelationshipId)) return Failure(400, "InvalidInput");
        var r = await new CreateEmptyCustomerOrder(owner, owner, owner, owner, owner, owner, owner).ExecuteAsync(new(input.RelationshipId), ct);
        return r.Code == CreateCustomerOrderCode.Success && r.Order is not null && owner.VersionOf(r.Order) is { } version ? Ok(CustomerView(r.Order, version)) : SalesFailure(r.Code.ToString());
    }
    [HttpPatch("customer-orders/{id}")]
    public async Task<IActionResult> AddLine(string id, [FromBody] AddCustomerLineInput? input, CancellationToken ct)
    {
        var v = Request.Headers.IfMatch.ToString();
        if (string.IsNullOrWhiteSpace(v) || string.IsNullOrWhiteSpace(input?.LineId) || string.IsNullOrWhiteSpace(input.ProductId) || string.IsNullOrWhiteSpace(input.Quantity?.Uom) || !decimal.TryParse(input.Quantity.Amount, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)) return Failure(400, "InvalidInput");
        try {
            var line = new Hamgam.Sales.Domain.CustomerOrderLine(new(input.LineId), new(input.ProductId), new(amount, new(input.Quantity.Uom)));
            var r = await new CustomerOrderActions(owner, owner, owner, owner, owner, owner, owner, TimeProvider.System).MaintainAsync(new(id), new(v), new(CustomerOrderEditKind.AddLine, Line: line), ct);
            return r.Code == CustomerOrderActionCode.Success && r.Order is not null && owner.VersionOf(r.Order) is { } version ? Ok(CustomerView(r.Order, version)) : SalesFailure(r.Code.ToString());
        } catch (ArgumentException) { return Failure(400, "InvalidInput"); }
    }
    [HttpPost("customer-orders/{id}/actions/accept")]
    public async Task<IActionResult> Accept(string id, CancellationToken ct)
    {
        var v = Request.Headers.IfMatch.ToString(); var key = Request.Headers["Idempotency-Key"].ToString();
        if (string.IsNullOrWhiteSpace(v) || string.IsNullOrWhiteSpace(key)) return Failure(400, "InvalidInput");
        var r = await new CustomerOrderActions(owner, owner, owner, owner, owner, owner, owner, TimeProvider.System).AcceptAsync(new(id), new(v), key, ct);
        var resultVersion = owner.AcceptedOutcomeVersion(key);
        return r.Code == CustomerOrderActionCode.Success && r.Order is not null && resultVersion is not null ? Ok(new { resource = CustomerView(r.Order, resultVersion), replayed = r.Replayed }) : SalesFailure(r.Code.ToString());
    }
    [HttpGet("customer-orders/{id}")]
    public IActionResult Customer(string id)
    {
        var c=owner.Customer; if(c is null || id!=c.Id.Value) return Failure(404, "NotFound");
        return Ok(CustomerView(c, owner.CustomerVersion));
    }
    private static object SalesView(Hamgam.Sales.Domain.SalesOrderDraft s, string version) => new { @ref = Ref("SalesOrder", s.Id.Value), version, facts = new {
        businessNumber = s.BusinessNumber.Value, relationship = Ref("CustomerRelationship", s.Relationship.Value), state = s.Commitment is null ? "Draft" : "Committed", source = Ref("CustomerOrder", s.Source.Value),
        lines = s.Lines.Select(l => new { lineId = l.Id.Value, sourceLineId = l.SourceLineId.Value, productId = l.Product.Value, quantity = Quantity(l.Quantity),
            price = l.Price is null ? null : new { amount = l.Price.Amount.ToString(CultureInfo.InvariantCulture), currency = l.Price.Currency.Value } }).ToArray() } };
    [HttpGet("sales-orders/{id}")]
    public IActionResult Sales(string id)
    {
        var s = owner.Sales;
        if (s is null || id != s.Id.Value) return Failure(404, "NotFound");
        return Ok(SalesView(s, owner.SalesVersion));
    }
    [HttpPost("customer-orders/{id}/actions/derive-sales-order")]
    public async Task<IActionResult> Derive(string id, CancellationToken ct)
    {
        var v = Request.Headers.IfMatch.ToString(); var key = Request.Headers["Idempotency-Key"].ToString();
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(v) || string.IsNullOrWhiteSpace(key)) return Failure(400, "InvalidInput");
        var r = await new DeriveSalesOrder(owner, owner, owner, owner, owner).ExecuteAsync(new(id), new(v), key, ct);
        return r.Code == DerivedOrderCode.Success && r.Order is not null && r.Version is not null ? Ok(new { resource = SalesView(r.Order, r.Version.OpaqueValue), replayed = r.Replayed }) : SalesFailure(r.Code.ToString());
    }
    [HttpPatch("sales-orders/{id}/draft")]
    public async Task<IActionResult> Price(string id, [FromBody] PriceInput? input, CancellationToken ct)
    {
        var v = Request.Headers.IfMatch.ToString();
        if (string.IsNullOrWhiteSpace(v) || string.IsNullOrWhiteSpace(input?.LineId) || string.IsNullOrWhiteSpace(input.Currency) || !decimal.TryParse(input.Amount, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)) return Failure(400, "InvalidInput");
        try {
            var r = await new SalesDraftAccess(owner, owner, owner, null).SetPriceAsync(new(id), new(v), new(input.LineId), new(amount, new(input.Currency)), ct);
            return r.Code == SalesOrderAccessCode.Success && r.Order is not null && r.Version is not null ? Ok(SalesView(r.Order, r.Version.OpaqueValue)) : SalesFailure(r.Code.ToString());
        } catch (ArgumentException) { return Failure(400, "InvalidInput"); }
    }
    [HttpPost("sales-orders/{id}/actions/commit")]
    public async Task<IActionResult> Commit(string id, CancellationToken ct)
    {
        var v = Request.Headers.IfMatch.ToString(); var key = Request.Headers["Idempotency-Key"].ToString();
        if (string.IsNullOrWhiteSpace(v) || string.IsNullOrWhiteSpace(key)) return Failure(400, "InvalidInput");
        var r = await new CommitSalesOrder(owner, owner, owner, owner, owner, owner, TimeProvider.System, owner).ExecuteAsync(new(id), new(v), key, ct);
        return r.Code == CommitSalesOrderCode.Success && r.Order is not null && r.Version is not null ? Ok(new { resource = SalesView(r.Order, r.Version.OpaqueValue), replayed = r.Replayed }) : SalesFailure(r.Code.ToString());
    }
    private ObjectResult SalesFailure(string code) {
        code = code switch { "DuplicateSource" or "DuplicateNumber" or "IdentityConflict" => "BusinessPrecondition", "RelationshipNotFound" => "NotFound", "PersistenceOutcomeUnknown" => "UnknownOutcome", "InvalidInput" or "NotFound" or "Unauthorized" or "UnknownOutcome" or "StaleConflict" or "IdempotencyConflict" or "BusinessPrecondition" or "InProgress" => code, _ => "TechnicalFailure" };
        return Failure(code switch { "InvalidInput" => 400, "NotFound" => 404, "Unauthorized" => 403, "UnknownOutcome" => 503, "StaleConflict" or "IdempotencyConflict" or "BusinessPrecondition" or "InProgress" => 409, _ => 500 }, code);
    }
    [HttpGet("fulfillments/{id}")]
    public IActionResult Fulfillment(string id) => owner.Plan is { } plan && owner.PlanVersion is { } version && plan.Id.Value == id ? Ok(PlanView(plan, version, owner.Delivered is not null ? "Completed" : owner.Departed > 0 ? "InProgress" : "Planned")) : Failure(404, "NotFound");
    [HttpGet("fulfillments/{id}/progress")]
    public async Task<IActionResult> Progress(string id, CancellationToken ct)
    {
        if (owner.Plan is not { } plan || owner.PlanVersion is not { } version || plan.Id.Value != id) return Failure(404, "NotFound");
        var result = await new ReadFulfillmentProgress(owner, owner, owner).ExecuteAsync(plan.SalesOrderId, plan.Lines[0].SalesOrderLineId, ct);
        if (result.Code != PlanFulfillmentCode.Success || result.View is null) return Failure(500, "TechnicalFailure");
        var view=result.View; var part=view.Parts.Single();
        return Ok(new { @ref = Ref("Fulfillment", id), version = version.OpaqueValue, facts = new {
            fulfillment = Ref("Fulfillment", id), salesOrderLineId = plan.Lines[0].SalesOrderLineId, committed = Quantity(view.Committed), delivered = Quantity(view.Delivered),
            terminated = Quantity(view.Terminated), remaining = Quantity(view.Remaining), openAllocated = Quantity(view.OpenAllocated), unallocated = Quantity(view.Unallocated),
            departed = Quantity(part.Departed), undeparted = Quantity(part.Undeparted) } });
    }
    [HttpPost("sales-orders/{id}/fulfillments")]
    public async Task<IActionResult> Plan(string id, [FromBody] PlanInput? request, CancellationToken ct)
    {
        var version = Request.Headers.IfMatch.ToString();
        if (string.IsNullOrWhiteSpace(version) || request?.SalesOrderId != id || string.IsNullOrWhiteSpace(request.WarehouseId) || request.Lines is null)
            return Failure(400, "InvalidInput");
        try
        {
            var lines = new List<FulfillmentAllocation>();
            foreach (var line in request.Lines)
            {
                if (line?.Quantity?.Amount is null || !decimal.TryParse(line.Quantity.Amount, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount) ||
                    string.IsNullOrWhiteSpace(line.LineId) || string.IsNullOrWhiteSpace(line.SalesOrderLineId) || string.IsNullOrWhiteSpace(line.Quantity.Uom))
                    return Failure(400, "InvalidInput");
                lines.Add(new(new(line.LineId), line.SalesOrderLineId, new(amount, new(line.Quantity.Uom))));
            }
            var service = new PlanFulfillment(owner, owner, owner, owner);
            var result = await service.ExecuteAsync(new(id), new(version), new(request.WarehouseId), lines, ct);
            return result.Code switch
            {
                PlanFulfillmentCode.Success when result.Fulfillment is not null && result.Version is not null => Ok(PlanView(result.Fulfillment, result.Version, "Planned")),
                PlanFulfillmentCode.InvalidInput => Failure(400, "InvalidInput"),
                PlanFulfillmentCode.NotFound => Failure(404, "NotFound"),
                PlanFulfillmentCode.Unauthorized => Failure(403, "Unauthorized"),
                PlanFulfillmentCode.StaleConflict => Failure(409, "StaleConflict"),
                PlanFulfillmentCode.BusinessPrecondition => Failure(409, "BusinessPrecondition"),
                PlanFulfillmentCode.UnknownOutcome => Failure(503, "UnknownOutcome"),
                _ => Failure(500, "TechnicalFailure")
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (ArgumentException) { return Failure(400, "InvalidInput"); }
    }
    [HttpPost("fulfillments/{id}/actions/depart")]
    public async Task<IActionResult> Depart(string id, [FromBody] DepartureInput? request, CancellationToken ct)
    {
        var version = Request.Headers.IfMatch.ToString(); var key = Request.Headers["Idempotency-Key"].ToString();
        if (string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(key) || request?.Quantity?.Amount is null ||
            string.IsNullOrWhiteSpace(request.LineId) || string.IsNullOrWhiteSpace(request.WarehouseId) || string.IsNullOrWhiteSpace(request.Quantity.Uom) || request.OccurredAt is null || request.Reservations is null ||
            !decimal.TryParse(request.Quantity.Amount, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var amount)) return Failure(400, "InvalidInput");
        try
        {
            var mapping = new List<ReservationConsumption>();
            foreach (var item in request.Reservations)
            {
                if (item?.Quantity?.Amount is null || string.IsNullOrWhiteSpace(item.ReservationId) || string.IsNullOrWhiteSpace(item.Quantity.Uom) ||
                    !decimal.TryParse(item.Quantity.Amount, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var reserved)) return Failure(400, "InvalidInput");
                mapping.Add(new(item.ReservationId, new(reserved, new(item.Quantity.Uom))));
            }
            var result = await new RecordStockDeparture(owner, owner, owner, owner).ExecuteAsync(new(id), new(request.LineId), new(version), key,
                request.WarehouseId, new(amount, new(request.Quantity.Uom)), request.OccurredAt.Value, mapping, ct);
            if (result.Code == DepartureCode.Success && result.Departure is { } fact && result.Version is { } resulting)
                return Ok(new { resource = new { @ref = Ref("StockDeparture", fact.Id.Value), version = resulting.OpaqueValue, facts = new {
                    fulfillment = Ref("Fulfillment", fact.FulfillmentId), lineId = fact.LineId, goodId = fact.GoodId, quantity = Quantity(fact.Quantity),
                    warehouseId = fact.WarehouseId, actorId = fact.Actor.Value, occurredAt = fact.OccurredAt,
                    reservations = fact.Consumption.Select(x => new { reservationId = x.ReservationId, quantity = Quantity(x.Quantity) }).ToArray() } }, replayed = result.Replayed });
            return result.Code switch { DepartureCode.InvalidInput => Failure(400, "InvalidInput"), DepartureCode.NotFound => Failure(404, "NotFound"),
                DepartureCode.Unauthorized => Failure(403, "Unauthorized"), DepartureCode.StaleConflict => Failure(409, "StaleConflict"),
                DepartureCode.IdempotencyConflict => Failure(409, "IdempotencyConflict"), DepartureCode.InProgress => Failure(409, "InProgress"),
                DepartureCode.BusinessPrecondition => Failure(409, "BusinessPrecondition"), DepartureCode.UnknownOutcome => Failure(503, "UnknownOutcome"), _ => Failure(500, "TechnicalFailure") };
        }
        catch (OperationCanceledException) { throw; }
        catch (ArgumentException) { return Failure(400, "InvalidInput"); }
    }
    private static object DeliveryFacts(SuccessfulDelivery delivery, DeliveryDocument document) => new {
        fulfillment = Ref("Fulfillment", delivery.Fulfillment.Value), fulfillmentState = "Completed", receiver = delivery.Receiver,
        actorId = delivery.Actor.Value, occurredAt = delivery.Occurrence, lines = delivery.Lines.Select(x => new { fulfillmentLineId = x.LineId.Value, salesOrderLineId = x.SalesOrderLineId, quantity = Quantity(x.Quantity) }).ToArray(),
        historicalDestination = Convert.ToBase64String(delivery.Destination.Content.ToArray()), document = Ref("Document", document.Id.Value), documentBusinessNumber = document.Number.Value };
    private static object DocumentFacts(DeliveryDocument document) => new { businessNumber = document.Number.Value, delivery = Ref("Delivery", document.Delivery.Id.Value),
        fulfillment = Ref("Fulfillment", document.Delivery.Fulfillment.Value), receiver = document.Delivery.Receiver, actorId = document.Delivery.Actor.Value, occurredAt = document.Delivery.Occurrence,
        lines = document.Delivery.Lines.Select(x => new { fulfillmentLineId = x.LineId.Value, salesOrderLineId = x.SalesOrderLineId, quantity = Quantity(x.Quantity) }).ToArray(),
        historicalDestination = Convert.ToBase64String(document.Delivery.Destination.Content.ToArray()) };
    [HttpPost("fulfillments/{id}/actions/deliver")]
    public async Task<IActionResult> Deliver(string id, [FromBody] DeliveryInput? request, CancellationToken ct)
    {
        var version = Request.Headers.IfMatch.ToString(); var key = Request.Headers["Idempotency-Key"].ToString();
        if (string.IsNullOrWhiteSpace(version) || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(request?.Receiver) || request.OccurredAt is null) return Failure(400, "InvalidInput");
        try
        {
            var result = await new RecordSuccessfulDelivery(owner, owner, owner, owner).ExecuteAsync(new(id), new(version), key, request.Receiver, request.OccurredAt.Value, ct);
            if (result.Code == DeliveryCode.Success && result.Delivery is { } delivery && result.Document is { } document && result.Version is { } resulting)
                return Ok(new { resource = new { @ref = Ref("Delivery", delivery.Id.Value), version = resulting.OpaqueValue, facts = DeliveryFacts(delivery, document) }, replayed = result.Replayed });
            return result.Code switch { DeliveryCode.InvalidInput => Failure(400, "InvalidInput"), DeliveryCode.NotFound => Failure(404, "NotFound"),
                DeliveryCode.Unauthorized => Failure(403, "Unauthorized"), DeliveryCode.StaleConflict => Failure(409, "StaleConflict"), DeliveryCode.IdempotencyConflict => Failure(409, "IdempotencyConflict"),
                DeliveryCode.InProgress => Failure(409, "InProgress"), DeliveryCode.BusinessPrecondition => Failure(409, "BusinessPrecondition"), DeliveryCode.UnknownOutcome => Failure(503, "UnknownOutcome"), _ => Failure(500, "TechnicalFailure") };
        }
        catch (OperationCanceledException) { throw; }
        catch (ArgumentException) { return Failure(400, "InvalidInput"); }
    }
    [HttpGet("fulfillments/{id}/delivery")]
    public async Task<IActionResult> ReadDelivery(string id, CancellationToken ct)
    {
        try
        {
            var result = await new ReadDeliveryHistory(owner, owner, owner).ByFulfillmentAsync(new(id), ct);
            if (result.Code == DeliveryReadCode.NotFound) return Failure(404, "NotFound");
            if (result.Code != DeliveryReadCode.Success || result.Delivery is null || result.Document is null || owner.Delivered?.Version is null) return Failure(500, "TechnicalFailure");
            return Ok(new { @ref = Ref("Delivery", result.Delivery.Id.Value), version = owner.Delivered.Version.OpaqueValue, facts = DeliveryFacts(result.Delivery, result.Document) });
        }
        catch (ArgumentException) { return Failure(400, "InvalidInput"); }
    }
    [HttpGet("delivery-documents/{id}")]
    public async Task<IActionResult> ReadDocument(string id, CancellationToken ct)
    {
        try
        {
            var result = await new ReadDeliveryHistory(owner, owner, owner).ByDocumentAsync(new(id), ct);
            if (result.Code == DeliveryReadCode.NotFound) return Failure(404, "NotFound");
            if (result.Code != DeliveryReadCode.Success || result.Document is null || owner.DocumentVersion is null) return Failure(500, "TechnicalFailure");
            return Ok(new { @ref = Ref("Document", result.Document.Id.Value), version = owner.DocumentVersion, facts = DocumentFacts(result.Document) });
        }
        catch (ArgumentException) { return Failure(400, "InvalidInput"); }
    }
}
