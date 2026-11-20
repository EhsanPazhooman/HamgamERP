using System.Globalization;
using System.Data;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Domain;
using Hamgam.Party.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.ApiHost.G12;

public sealed record CheckpointLine(string LineId,string ProductOrSalesLineId,string Amount,string Uom);
public sealed record CustomerCreateRequest(string RelationshipId,string IdempotencyKey,CheckpointLine[] Lines);
public sealed record VersionedCommand(string ExpectedVersion,string IdempotencyKey);
public sealed record SalesPriceRequest(string ExpectedVersion,string LineId,string Amount,string Currency);
public sealed record PlanRequest(string SalesOrderId,string ExpectedVersion,string WarehouseId,CheckpointLine[] Lines,string? RequestKey=null);
public sealed record DestinationRequest(string ExpectedVersion,string Context,string Locality,string FullAddress);
public sealed record DepartureReservationRequest(string ReservationId,string Amount,string Uom);
public sealed record DepartureRequest(string ExpectedVersion,string IdempotencyKey,string LineId,string WarehouseId,string Amount,string Uom,DateTimeOffset OccurredAt,DepartureReservationRequest[]? Reservations=null);
public sealed record DeliveryRequest(string ExpectedVersion,string IdempotencyKey,string Receiver,DateTimeOffset OccurredAt);

// Deliberately excluded from MVC discovery and not mapped by the production host.
// These adapters never accept actor or company from the request; each application
// service applies its own operation authorization and owner transaction contract.
[NonController,ApiController,Route("candidate/checkpoint")]
public sealed class G12CheckpointCommands(IServiceProvider services) : ControllerBase
{
    private async ValueTask<bool> HasContext(CancellationToken ct)
    {
        var accessor=services.GetService<IEffectiveContextAccessor>();
        if(accessor is null) return false;
        try { var context=await accessor.GetAsync(ct); return context?.Actor is not null && context.Company is not null; }
        catch(OperationCanceledException) { throw; }
        catch(Exception) { return false; }
    }
    private IActionResult Result(string code,object? body=null) => code switch {
        "Success" when body is not null => Ok(body), "Success" => StatusCode(503,new { code="UnknownOutcome" }), "InvalidInput" => BadRequest(new { code }),
        "Unauthorized" => StatusCode(403,new { code }), "NotFound" or "RelationshipNotFound" => NotFound(new { code="NotFound" }),
        "StaleConflict" or "IdempotencyConflict" or "CorrelationConflict" or "DuplicateSource" or "IdentityConflict" or "DuplicateNumber" or "InProgress" => Conflict(new { code }),
        "BusinessPrecondition" => UnprocessableEntity(new { code }),
        "UnknownOutcome" or "PersistenceOutcomeUnknown" => StatusCode(503,new { code="UnknownOutcome" }),
        _ => StatusCode(503,new { code="TechnicalFailure" }) };
    private static Quantity Quantity(string amount,string uom) => new(decimal.Parse(amount,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture),new(uom));
    private static bool Invalid(Exception e) => e is ArgumentException or FormatException or OverflowException;
    private static object DerivedResult(SalesOrderDraft order,SalesOrderVersion version,bool replayed) => new {
        id=order.Id.Value,number=order.BusinessNumber.Value,version=version.OpaqueValue,replayed,sourceOrderId=order.Source?.Value,
        lines=order.Lines.Select(line=>new { lineId=line.Id.Value,sourceLineId=line.SourceLineId?.Value,productId=line.Product.Value,
            quantity=new { amount=line.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=line.Quantity.Uom.Value } }).ToArray() };
    private static object AcceptedResult(CustomerOrder order,CustomerOrderVersion version,bool replayed) => new {
        id=order.Id.Value,number=order.BusinessNumber.Value,version=version.OpaqueValue,replayed,
        acceptance=new { actorId=order.Acceptance!.Actor.Value,occurredAt=order.Acceptance.At },
        lines=order.Lines.Select(line=>new { lineId=line.Id.Value,productId=line.Product.Value,
            quantity=new { amount=line.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=line.Quantity.Uom.Value } }).ToArray() };
    private static object CommittedResult(SalesOrderDraft order,SalesOrderVersion version,bool replayed) => new {
        id=order.Id.Value,number=order.BusinessNumber.Value,version=version.OpaqueValue,replayed,sourceOrderId=order.Source?.Value,
        commitment=new { actorId=order.Commitment!.Actor.Value,occurredAt=order.Commitment.At,
            party=new { kind=order.Commitment.Party!.Kind.ToString(),id=order.Commitment.Party.Id },
            lines=order.Commitment.Lines.Select(line=>new { lineId=line.Id.Value,sourceLineId=line.SourceLineId?.Value,productId=line.Product.Value,productKind=line.ProductKind.ToString(),
                quantity=new { amount=line.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=line.Quantity.Uom.Value },
                price=new { amount=line.Price.Amount.ToString(CultureInfo.InvariantCulture),currency=line.Price.Currency.Value } }).ToArray() } };
    private static object PlannedResult(PlannedFulfillment plan,FulfillmentVersion version) => new {
        id=plan.Id.Value,number=plan.BusinessNumber.Value,version=version.OpaqueValue,salesOrderId=plan.SalesOrderId,warehouseId=plan.WarehouseId,
        lines=plan.Lines.Select(line=>new { lineId=line.Id.Value,salesOrderLineId=line.SalesOrderLineId,
            quantity=new { amount=line.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=line.Quantity.Uom.Value } }).ToArray() };

    [HttpPost("customer-orders")]
    public async Task<IActionResult> Create(CustomerCreateRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable");
        var service=services.GetService<CreateEmptyCustomerOrder>(); var writer=services.GetService<IAtomicCustomerOrderCreator>();
        if(service is null || writer is not CoordinatedCustomerOrderCreator { CheckpointGoodOnly:true }) return Result("TechnicalFailure");
        try {
            var lines=request.Lines.Select(l=>new CustomerOrderLine(new(l.LineId),new(l.ProductOrSalesLineId),Quantity(l.Amount,l.Uom))).ToArray();
            var r=await service.ExecuteAtomicAsync(new CustomerRelationshipId(request.RelationshipId),lines,request.IdempotencyKey,writer,ct);
            return Result(r.Code.ToString(),r.Order is null || r.Version is null || string.IsNullOrWhiteSpace(r.Version.OpaqueValue) ? null : new { id=r.Order.Id.Value,number=r.Order.BusinessNumber.Value,version=r.Version.OpaqueValue });
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    // Recovery only reads the original evidence; missing evidence is never
    // treated as permission to execute creation again.
    [HttpPost("customer-orders/recover-create")]
    public async Task<IActionResult> RecoverCreate(CustomerCreateRequest request,CancellationToken ct)
    {
        var contexts=services.GetService<IEffectiveContextAccessor>();
        var authorizer=services.GetService<ISalesCreateAuthorizer>();
        var writer=services.GetService<SqlCustomerOrderCreator>();
        if(contexts is null || authorizer is null || writer is null) return Result("ContextUnavailable");
        try {
            var context=await contexts.GetAsync(ct);
            if(context?.Actor is null || context.Company is null) return Result("ContextUnavailable");
            if(!await authorizer.CanCreateCustomerOrderAsync(context,ct)) return Result("Unauthorized");
            if(request.Lines is null || string.IsNullOrWhiteSpace(request.IdempotencyKey)) return Result("InvalidInput");
            var lines=request.Lines.Select(l=>new CustomerOrderLine(new(l.LineId),new(l.ProductOrSalesLineId),Quantity(l.Amount,l.Uom))).ToArray();
            var result=await writer.RecoverAsync(context.Company,new(request.RelationshipId),lines,request.IdempotencyKey,ct);
            if(result.Status==AtomicOrderCreateStatus.Conflict) return Result("IdempotencyConflict");
            if(result.Status!=AtomicOrderCreateStatus.Replayed || result.Order is null || result.Version is null || result.Order.Company!=context.Company || string.IsNullOrWhiteSpace(result.Version.OpaqueValue)) return Result("UnknownOutcome");
            return Result("Success",new { id=result.Order.Id.Value,number=result.Order.BusinessNumber.Value,version=result.Version.OpaqueValue,replayed=true });
        } catch(OperationCanceledException) { throw; }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
        catch(Exception) { return Result("UnknownOutcome"); }
    }
    [HttpPost("customer-orders/{id}/accept")]
    public async Task<IActionResult> Accept(string id,VersionedCommand request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<CustomerOrderActions>(); if(service is null) return Result("TechnicalFailure");
        try { var r=await service.AcceptAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,ct); return Result(r.Code.ToString(),r.Order?.Acceptance is null || r.Version is null?null:AcceptedResult(r.Order,r.Version,r.Replayed)); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("customer-orders/{id}/recover-acceptance")]
    public async Task<IActionResult> RecoverAcceptance(string id,VersionedCommand request,CancellationToken ct)
    {
        var contexts=services.GetService<IEffectiveContextAccessor>(); var authorizer=services.GetService<ISalesOrderActionAuthorizer>();
        var writer=services.GetService<SqlCustomerOrderMaintenance>();
        if(contexts is null || authorizer is null || writer is null) return Result("ContextUnavailable");
        try {
            var context=await contexts.GetAsync(ct);
            if(context?.Actor is null || context.Company is null) return Result("ContextUnavailable");
            if(!await authorizer.CanAcceptAsync(context,ct)) return Result("Unauthorized");
            var orderId=new CustomerOrderId(id);
            if(string.IsNullOrWhiteSpace(request.ExpectedVersion) || string.IsNullOrWhiteSpace(request.IdempotencyKey)) return Result("InvalidInput");
            var result=await writer.RecoverAcceptanceAsync(context.Company,orderId,new(request.ExpectedVersion),request.IdempotencyKey,ct);
            if(result.Status==SqlMaintenanceStatus.IdempotencyConflict) return Result("IdempotencyConflict");
            if(result.Status!=SqlMaintenanceStatus.Replayed || result.Order is null || result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue) || result.Order.Company!=context.Company || result.Order.Id!=orderId || result.Order.State!=CustomerOrderState.Accepted) return Result("UnknownOutcome");
            if(result.Order.Acceptance is null) return Result("UnknownOutcome");
            return Result("Success",AcceptedResult(result.Order,result.Version,true));
        } catch(OperationCanceledException) { throw; }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
        catch(Exception) { return Result("UnknownOutcome"); }
    }
    [HttpPost("customer-orders/{id}/derive-sales-order")]
    public async Task<IActionResult> Derive(string id,VersionedCommand request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<DeriveSalesOrder>(); if(service is null) return Result("TechnicalFailure");
        try { var r=await service.ExecuteAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,ct); return Result(r.Code.ToString(),r.Order is null || r.Version is null?null:DerivedResult(r.Order,r.Version,r.Replayed)); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("customer-orders/{id}/recover-derivation")]
    public async Task<IActionResult> RecoverDerivation(string id,VersionedCommand request,CancellationToken ct)
    {
        var contexts=services.GetService<IEffectiveContextAccessor>(); var authorizer=services.GetService<IDerivedOrderAuthorizer>();
        var replay=services.GetService<ISalesMaterialReplayStore>(); var db=services.GetService<SalesOrderPersistenceContext>();
        if(contexts is null || authorizer is null || replay is null || db is null) return Result("ContextUnavailable");
        try {
            var context=await contexts.GetAsync(ct);
            if(context?.Actor is null || context.Company is null) return Result("ContextUnavailable");
            if(!await authorizer.CanDeriveAsync(context,ct)) return Result("Unauthorized");
            _=new CustomerOrderId(id);
            if(string.IsNullOrWhiteSpace(request.ExpectedVersion) || string.IsNullOrWhiteSpace(request.IdempotencyKey)) return Result("InvalidInput");
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var result=await replay.BeginAsync(tx.GetDbTransaction(),SalesMaterialAction.Derive,context.Company,context.Actor,id,request.ExpectedVersion,request.IdempotencyKey,ct);
            if(result.Status==SalesMaterialReplayStatus.Conflict) return Result("IdempotencyConflict");
            if(result.Status!=SalesMaterialReplayStatus.Replay || result.Order is null || result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue) || result.Order.Company!=context.Company || result.Order.Source?.Value!=id || result.Order.Commitment is not null) return Result("UnknownOutcome");
            return Result("Success",DerivedResult(result.Order,result.Version,true));
        } catch(OperationCanceledException) { throw; }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
        catch(Exception) { return Result("UnknownOutcome"); }
    }
    [HttpPost("sales-orders/{id}/commit")]
    public async Task<IActionResult> Commit(string id,VersionedCommand request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<CommitSalesOrder>(); if(service is null) return Result("TechnicalFailure");
        try { var r=await service.ExecuteAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,ct); return Result(r.Code.ToString(),r.Order?.Commitment?.Party is null || r.Version is null?null:CommittedResult(r.Order,r.Version,r.Replayed)); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("sales-orders/{id}/recover-commit")]
    public async Task<IActionResult> RecoverCommit(string id,VersionedCommand request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<RecoverSalesCommitment>(); if(service is null) return Result("TechnicalFailure");
        try { var r=await service.ExecuteAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,ct); return Result(r.Code.ToString(),r.Order?.Commitment?.Party is null || r.Version is null?null:CommittedResult(r.Order,r.Version,r.Replayed)); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("sales-orders/{id}/line-price")]
    public async Task<IActionResult> SetPrice(string id,SalesPriceRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<SalesDraftAccess>(); if(service is null) return Result("TechnicalFailure");
        try {
            var price=new MonetaryAmount(decimal.Parse(request.Amount,NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture),new CurrencyId(request.Currency));
            var r=await service.SetPriceAsync(new(id),new(request.ExpectedVersion),new(request.LineId),price,ct);
            return Result(r.Code.ToString(),r.Order is null || r.Version is null?null:new { id=r.Order.Id.Value,version=r.Version.OpaqueValue });
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("fulfillments")]
    public async Task<IActionResult> Plan(PlanRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<PlanFulfillment>(); if(service is null) return Result("TechnicalFailure");
        try { if(string.IsNullOrWhiteSpace(request.RequestKey) || request.Lines is null) return Result("InvalidInput"); var lines=request.Lines.Select(l=>new FulfillmentAllocation(new(l.LineId),l.ProductOrSalesLineId,Quantity(l.Amount,l.Uom))).ToArray();
            var r=await service.ExecuteWithDestinationAsync(new(request.SalesOrderId),new(request.ExpectedVersion),new(request.WarehouseId),lines,null,ct,request.RequestKey);
            return Result(r.Code.ToString(),r.Fulfillment is null || r.Version is null?null:PlannedResult(r.Fulfillment,r.Version)); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("fulfillments/recover-create")]
    public async Task<IActionResult> RecoverPlan(PlanRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<PlanFulfillment>(); if(service is null) return Result("TechnicalFailure");
        try { if(string.IsNullOrWhiteSpace(request.RequestKey) || request.Lines is null) return Result("InvalidInput"); var lines=request.Lines.Select(l=>new FulfillmentAllocation(new(l.LineId),l.ProductOrSalesLineId,Quantity(l.Amount,l.Uom))).ToArray();
            var r=await service.ExecuteWithDestinationAsync(new(request.SalesOrderId),new(request.ExpectedVersion),new(request.WarehouseId),lines,null,ct,request.RequestKey,true);
            return Result(r.Code.ToString(),r.Fulfillment is null || r.Version is null || !r.Replayed?null:PlannedResult(r.Fulfillment,r.Version));
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("fulfillments/{id}/destination")]
    public async Task<IActionResult> Destination(string id,DestinationRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<ChangeFulfillmentDestination>(); if(service is null) return Result("TechnicalFailure");
        try { var r=await service.ExecuteAsync(new(id),new(request.ExpectedVersion),CheckpointDestinationSnapshot.Create(request.Context,request.Locality,request.FullAddress),ct);
            var saved=r.Fulfillment?.Destination;
            return Result(r.Code.ToString(),r.Fulfillment is null || r.Version is null || saved is null?null:new { id=r.Fulfillment.Id.Value,version=r.Version.OpaqueValue,
                destination=new { contextBase64=Convert.ToBase64String(saved.Context.ToArray()),addressBase64=Convert.ToBase64String(saved.Address.ToArray()) } }); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("fulfillments/{id}/recover-destination")]
    public async Task<IActionResult> RecoverDestination(string id,DestinationRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<ChangeFulfillmentDestination>(); if(service is null) return Result("TechnicalFailure");
        try { var r=await service.RecoverAsync(new(id),CheckpointDestinationSnapshot.Create(request.Context,request.Locality,request.FullAddress),ct); var saved=r.Fulfillment?.Destination;
            return Result(r.Code.ToString(),r.Fulfillment is null || r.Version is null || saved is null?null:new { id=r.Fulfillment.Id.Value,version=r.Version.OpaqueValue,
                destination=new { contextBase64=Convert.ToBase64String(saved.Context.ToArray()),addressBase64=Convert.ToBase64String(saved.Address.ToArray()) } });
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("fulfillments/{id}/departures")]
    public async Task<IActionResult> Depart(string id,DepartureRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<RecordStockDeparture>(); if(service is null) return Result("TechnicalFailure");
        try { var mapping=(request.Reservations ?? []).Select(x=>new ReservationConsumption(x.ReservationId,Quantity(x.Amount,x.Uom))).ToArray();
            var r=await service.ExecuteAsync(new(id),new(request.LineId),new(request.ExpectedVersion),request.IdempotencyKey,request.WarehouseId,Quantity(request.Amount,request.Uom),request.OccurredAt,mapping,ct);
            return Result(r.Code.ToString(),r.Departure is null || r.Version is null?null:DepartureResultView(r.Departure,r.Version,r.Replayed)); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    private static object DepartureResultView(StockDeparture departure,FulfillmentVersion version,bool replayed)=>new { id=departure.Id.Value,version=version.OpaqueValue,replayed,fulfillmentId=departure.FulfillmentId,lineId=departure.LineId,goodId=departure.GoodId,warehouseId=departure.WarehouseId,
        quantity=new { amount=departure.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=departure.Quantity.Uom.Value },actorId=departure.Actor.Value,occurredAt=departure.OccurredAt };
    [HttpPost("fulfillments/{id}/recover-departure")]
    public async Task<IActionResult> RecoverDeparture(string id,DepartureRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<RecoverStockDeparture>(); if(service is null) return Result("TechnicalFailure");
        try { var mapping=(request.Reservations ?? []).Select(x=>new ReservationConsumption(x.ReservationId,Quantity(x.Amount,x.Uom))).ToArray();
            var r=await service.ExecuteAsync(new(id),new(request.LineId),new(request.ExpectedVersion),request.IdempotencyKey,request.WarehouseId,Quantity(request.Amount,request.Uom),request.OccurredAt,mapping,ct);
            return Result(r.Code.ToString(),r.Departure is null || r.Version is null || !r.Replayed?null:DepartureResultView(r.Departure,r.Version,true));
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("fulfillments/{id}/delivery")]
    public async Task<IActionResult> Deliver(string id,DeliveryRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<RecordSuccessfulDelivery>(); if(service is null) return Result("TechnicalFailure");
        try { var r=await service.ExecuteAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,request.Receiver,request.OccurredAt,ct);
            return Result(r.Code.ToString(),r.Delivery is null || r.Document is null || r.Version is null?null:new { deliveryId=r.Delivery.Id.Value,documentId=r.Document.Id.Value,number=r.Document.Number.Value,version=r.Version.OpaqueValue,replayed=r.Replayed }); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
}
