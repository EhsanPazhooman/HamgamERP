using System.Globalization;
using System.Data;
using System.Text.Json;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Hamgam.Party.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.ApiHost.G12;

public sealed record CheckpointBundle(Guid GroupId, string Code, string Name)
{
    public CustomerOrderBundle Snapshot() => new(GroupId, Code, Name);
}
public sealed record CheckpointLine(string LineId,string ProductOrSalesLineId,string Amount,string? Uom=null,CheckpointBundle? Bundle=null);
public sealed record CustomerCreateRequest(string RelationshipId,string IdempotencyKey,CheckpointLine[] Lines,string? Notes=null,
    string? ExpectedCompanyId=null,string? ExpectedActorId=null);
public sealed record CustomerCreateIntentRequest(string RelationshipId,string IdempotencyKey,CheckpointLine[] Lines,Guid EnvironmentId,long Generation,string? Notes=null);
public sealed record CustomerCreateIntentRecoveryRequest(string IdempotencyKey,Guid EnvironmentId);
public sealed record CustomerCreateKeyRecoveryRequest(string IdempotencyKey);
public sealed record CustomerCreateKeyClosureRequest(string IdempotencyKey,string ExpectedCompanyId,string ExpectedActorId);
public sealed record VersionedCommand(string ExpectedVersion,string IdempotencyKey,AcceptancePriceRequest? Pricing=null);
public sealed record CustomerRejectionRequest(string ExpectedVersion,string IdempotencyKey,string? Reason);
public sealed record FulfillmentCancellationRequest(string ExpectedVersion,string IdempotencyKey,string Reason);
public sealed record RelationshipLifecycleRequest(string ExpectedVersion,string IdempotencyKey,string Target);
public sealed record SalesTerminationRequest(string LineId,string ExpectedVersion,string IdempotencyKey,string Amount,string Uom,string Reason);
public sealed record SalesFinalizationRequest(string ExpectedVersion,string IdempotencyKey,string Action,string? Reason);
public sealed record SalesOutcomeRecoveryRequest(string IdempotencyKey,string? Action);
public sealed record SalesPriceRequest(string ExpectedVersion,string LineId,string Amount,string Currency,string? IdempotencyKey=null);
public sealed record CorrelatedSalesPriceRequest(string ExpectedVersion,string IdempotencyKey,string LineId,string? Amount,string? Currency);
public sealed record PlanRequest(string SalesOrderId,string ExpectedVersion,string WarehouseId,CheckpointLine[] Lines,string? RequestKey=null);
public sealed record DestinationRequest(string ExpectedVersion,string Context,string Locality,string FullAddress,string? IdempotencyKey=null);
public sealed record CorrelatedDestinationRequest(string ExpectedVersion,string IdempotencyKey,string Context,string Locality,string FullAddress);
public sealed record DepartureReservationRequest(string ReservationId,string Amount,string Uom);
public sealed record DepartureRequest(string ExpectedVersion,string IdempotencyKey,string LineId,string WarehouseId,string Amount,string Uom,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(DepartureOccurrenceJsonConverter))] DateTimeOffset OccurredAt,DepartureReservationRequest[]? Reservations=null);
public sealed record DepartureReviewRequest(string ExpectedVersion,string LineId,string WarehouseId,string Amount,string Uom,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(DepartureOccurrenceJsonConverter))] DateTimeOffset OccurredAt,DepartureReservationRequest[]? Reservations=null);
public sealed record DeliveryRequest(string ExpectedVersion,string IdempotencyKey,string Receiver,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(DepartureOccurrenceJsonConverter))] DateTimeOffset OccurredAt);
public sealed record DeliveryReviewRequest(string ExpectedVersion,string Receiver,
    [property: System.Text.Json.Serialization.JsonConverter(typeof(DepartureOccurrenceJsonConverter))] DateTimeOffset OccurredAt);
public sealed record ReservationRequest(string ExpectedVersion,string IdempotencyKey,string? LineId,string? WarehouseId,string Amount,string Uom,DateTimeOffset OccurredAt);
public sealed record ReservationPolicyRequest(string IdempotencyKey,long ExpectedRevision,string Policy,DateTimeOffset OccurredAt);
public sealed record ShipmentRequest(string ExpectedVersion,string IdempotencyKey,string Movement,string? Carrier,string? Tracking,string? Route,DateTimeOffset OccurredAt);
public sealed record DirectSalesLineRequest(string LineId,string ProductId,string Amount,string Uom,string? Price,string? Currency);
public sealed record DirectSalesCreateRequest(string RelationshipId,string IdempotencyKey,DirectSalesLineRequest[]? Lines);
public sealed record DirectSalesMaintenanceRequest(string ExpectedVersion,string Action,string? RelationshipId,DirectSalesLineRequest? Line,string? IdempotencyKey=null);

// Deliberately excluded from MVC discovery and not mapped by the production host.
// These adapters never accept actor or company from the request; each application
// service applies its own operation authorization and owner transaction contract.
[NonController,ApiController,Route("candidate/checkpoint")]
public sealed class G12CheckpointCommands(IServiceProvider services) : ControllerBase
{
    public async Task<IActionResult> CustomerCreateIntentCapability(CancellationToken ct)
    {
        var contexts=services.GetService<IEffectiveContextAccessor>();var authorizer=services.GetService<ISalesCreateAuthorizer>();var db=services.GetService<SalesOrderPersistenceContext>();var authority=services.GetService<ICustomerCreateEnvironmentAuthority>();
        if(contexts is null || authorizer is null || db is null || authority is null)return Result("ContextUnavailable");
        try {
            var context=await contexts.GetAsync(ct);if(context?.Actor is null || context.Company is null)return Result("ContextUnavailable");
            if(!await authorizer.CanCreateCustomerOrderAsync(context,ct))return Result("Unauthorized");
            if(!Guid.TryParseExact(Environment.GetEnvironmentVariable("HAMGAM_CUSTOMER_CREATE_ENVIRONMENT"),"D",out var environment) || environment==Guid.Empty)return Result("TechnicalFailure");
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if(!await authority.IsCurrentAsync(environment,ct))return Result("TechnicalFailure");
            await tx.CommitAsync(ct);return Ok(new {available=true,environmentId=environment});
        } catch(OperationCanceledException){throw;} catch(Exception){return Result("TechnicalFailure");}
    }
    // Candidate operations deliberately not mapped by the host until all rollout
    // and reconciliation authorization gates are satisfied.
    public async Task<IActionResult> PrepareCustomerCreate(CustomerCreateIntentRequest request,CancellationToken ct)
    {
        var contexts=services.GetService<IEffectiveContextAccessor>();var authorizer=services.GetService<ISalesCreateAuthorizer>();var writer=services.GetService<SqlCustomerOrderCreator>();
        if(contexts is null || authorizer is null || writer is null)return Result("ContextUnavailable");
        try {
            var context=await contexts.GetAsync(ct);if(context?.Actor is null || context.Company is null)return Result("ContextUnavailable");
            if(!await authorizer.CanCreateCustomerOrderAsync(context,ct))return Result("Unauthorized");
            if(request is null || request.Lines is null || request.Generation!=0 || string.IsNullOrWhiteSpace(request.IdempotencyKey))return Result("InvalidInput");
            var lines=await ResolveCustomerLines(request.Lines,ct);
            var outcome=await writer.PrepareGuardedAsync(context.Company,context.Actor,new(request.RelationshipId),lines,request.IdempotencyKey,request.EnvironmentId,ct,request.Notes);
            if(outcome==AtomicOrderCreateStatus.Prepared)return Ok(new {state="Prepared",generation=0});
            return Result(outcome==AtomicOrderCreateStatus.Conflict?"IdempotencyConflict":"UnknownOutcome");
        } catch(OperationCanceledException){throw;} catch(Exception e) when(Invalid(e)){return Result("InvalidInput");} catch(Exception){return Result("UnknownOutcome");}
    }
    public async Task<IActionResult> ExecuteCustomerCreate(CustomerCreateIntentRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct))return Result("ContextUnavailable");
        var service=services.GetService<CreateEmptyCustomerOrder>();var coordinator=services.GetService<CoordinatedCustomerOrderCreator>();
        if(service is null || coordinator is null || !coordinator.CheckpointGoodOnly)return Result("TechnicalFailure");
        try {
            if(request is null || request.Lines is null || request.Generation<0)return Result("InvalidInput");
            var lines=await ResolveCustomerLines(request.Lines,ct);
            var result=await service.ExecuteAtomicAsync(new(request.RelationshipId),lines,request.IdempotencyKey,coordinator.ForGuard(new(request.EnvironmentId,request.Generation,1)),ct,request.Notes);
            return Result(result.Code.ToString(),result.Order is null || result.Version is null?null:new {id=result.Order.Id.Value,number=result.Order.BusinessNumber.Value,version=result.Version.OpaqueValue,notes=result.Order.Notes});
        } catch(OperationCanceledException){throw;} catch(UnauthorizedAccessException){return Result("Unauthorized");} catch(Exception e) when(Invalid(e)){return Result("InvalidInput");} catch(Exception){return Result("UnknownOutcome");}
    }
    public async Task<IActionResult> RecoverCustomerCreateIntent(CustomerCreateIntentRecoveryRequest request,CancellationToken ct)
    {
        var contexts=services.GetService<IEffectiveContextAccessor>();var authorizer=services.GetService<ISalesCreateAuthorizer>();var writer=services.GetService<SqlCustomerOrderCreator>();
        if(contexts is null || authorizer is null || writer is null)return Result("ContextUnavailable");
        try {
            var context=await contexts.GetAsync(ct);if(context?.Actor is null || context.Company is null)return Result("ContextUnavailable");
            if(!await authorizer.CanCreateCustomerOrderAsync(context,ct))return Result("Unauthorized");
            if(request is null || string.IsNullOrWhiteSpace(request.IdempotencyKey))return Result("InvalidInput");
            var result=await writer.RecoverGuardedAsync(context.Company,context.Actor,request.IdempotencyKey,request.EnvironmentId,ct);
            if(result.Status==AtomicOrderCreateStatus.Prepared)return Ok(new {state="Prepared"});
            if(result.Status==AtomicOrderCreateStatus.Fenced)return Ok(new {state="Fenced"});
            if(result.Status!=AtomicOrderCreateStatus.Replayed || result.Order is null || result.Version is null)return Result("UnknownOutcome");
            return Ok(new {state="Committed",id=result.Order.Id.Value,number=result.Order.BusinessNumber.Value,version=result.Version.OpaqueValue,notes=result.Order.Notes,replayed=true});
        } catch(OperationCanceledException){throw;} catch(Exception e) when(Invalid(e)){return Result("InvalidInput");} catch(Exception){return Result("UnknownOutcome");}
    }
    public async Task<IActionResult> RecoverSalesOutcome(string id,SalesOutcomeRecoveryRequest request,bool termination,CancellationToken ct)
    {
        if(termination) {
            var service=services.GetService<SqlSalesTerminationCoordinator>();if(service is null)return Result("TechnicalFailure");
            var result=await service.RecoverByKeyAsync(id,request.IdempotencyKey,ct);return Result(result.Code,result.Fact is null?null:new {fact=result.Fact,originalVersion=result.OriginalVersion,replayed=true});
        }
        var final=services.GetService<SqlSalesFinalizationCoordinator>();if(final is null)return Result("TechnicalFailure");
        var outcome=await final.RecoverByKeyAsync(id,request.IdempotencyKey,request.Action ?? "",ct);return Result(outcome.Code,outcome.Fact is null?null:new {fact=outcome.Fact,originalVersion=outcome.OriginalVersion,replayed=true});
    }
    public async Task<IActionResult> SalesFinalizationRead(string id,CancellationToken ct)
    {
        var reader=services.GetService<SqlSalesFinalizationRead>();if(reader is null)return Result("TechnicalFailure");var result=await reader.ReadAsync(id,ct);return Result(result.Code,result.View);
    }
    public async Task<IActionResult> SalesFinalization(string id,SalesFinalizationRequest request,bool recovery,CancellationToken ct)
    {
        var service=services.GetService<SqlSalesFinalizationCoordinator>();if(service is null)return Result("TechnicalFailure");
        var result=await service.ExecuteAsync(new(id,request.ExpectedVersion,request.IdempotencyKey,request.Action,request.Reason),recovery,ct);return Result(result.Code,result.Fact is null?null:new { fact=result.Fact,replayed=result.Replayed });
    }
    public async Task<IActionResult> SalesTermination(string id,SalesTerminationRequest request,bool recovery,CancellationToken ct)
    {
        var service=services.GetService<SqlSalesTerminationCoordinator>();if(service is null)return Result("TechnicalFailure");
        try {var result=await service.ExecuteAsync(new(id,request.LineId,request.ExpectedVersion,request.IdempotencyKey,Quantity(request.Amount,request.Uom),request.Reason),recovery,ct);return Result(result.Code,result.Fact is null?null:new { fact=result.Fact,replayed=result.Replayed });}
        catch(Exception e) when(Invalid(e)) {return Result("InvalidInput");}
    }
    private static object RelationshipView(Hamgam.Party.Contracts.VersionedRelationship item,bool replayed)=>new { id=item.Relationship.Id.Value,companyId=item.Relationship.Company.Value,state=item.Relationship.State.ToString(),version=item.Version.OpaqueValue,replayed,history=item.Relationship.History.Select(x=>new { state=x.State.ToString(),actorId=x.Actor.Value,occurredAt=x.At }).ToArray() };
    public async Task<IActionResult> RelationshipLifecycle(string id,RelationshipLifecycleRequest? request,bool recovery,CancellationToken ct)
    {
        var service=services.GetService<PartyLifecycleService>(); if(service is null)return Result("TechnicalFailure");
        try {
            if(request is null) {var read=await service.EligibilityAsync(new(id),ct);return Result(read.Code.ToString(),read.Value is null?null:new { relationship=RelationshipView(read.Value.Current,false),displayName=read.Value.Current.Relationship.DisplayName,read.Value.CaptureOpenRequest,read.Value.AcceptOrder,read.Value.CreateCommitment,read.Value.ExecuteExistingValidCommitment });}
            if(!Enum.TryParse<CustomerRelationshipState>(request.Target,false,out var target) || target is not (CustomerRelationshipState.Active or CustomerRelationshipState.Inactive))return Result("InvalidInput");
            var outcome=recovery?await service.RecoverAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,target,ct):target==CustomerRelationshipState.Active?await service.ReactivateAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,ct):await service.InactivateAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,ct);
            return Result(outcome.Code.ToString(),outcome.Value is null?null:RelationshipView(outcome.Value,outcome.Replayed));
        } catch(Exception e) when(Invalid(e)) {return Result("InvalidInput");}
    }
    public async Task<IActionResult> CancelFulfillment(string id,FulfillmentCancellationRequest request,bool recovery,CancellationToken ct)
    {
        try {
            CancelFulfillmentResult result;
            if(recovery) {var replay=services.GetService<SqlFulfillmentCancellationReplay>();if(replay is null)return Result("TechnicalFailure"); result=await replay.RecoverAsync(services.GetService<IEffectiveContextAccessor>(),services.GetService<ICancelFulfillmentAuthorizer>(),new(id),new(request.ExpectedVersion),request.IdempotencyKey,request.Reason,ct);}
            else {var command=services.GetService<CancelPlannedFulfillment>();if(command is null)return Result("TechnicalFailure");result=await command.ExecuteAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,request.Reason,ct);}
            return Result(result.Code.ToString(),result.Fulfillment?.Cancellation is null || result.Version is null?null:new { id=result.Fulfillment.Id.Value,version=result.Version.OpaqueValue,replayed=result.Replayed,cancellation=new { actorId=result.Fulfillment.Cancellation.Actor.Value,occurredAt=result.Fulfillment.Cancellation.At,reason=result.Fulfillment.Cancellation.Reason } });
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    public async Task<IActionResult> Reject(string id,CustomerRejectionRequest request,bool recovery,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlCustomerOrderRejection>(); if(coordinator is null) return Result("TechnicalFailure");
        try { var result=await coordinator.ExecuteAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,request.Reason,recovery,ct);
            return Result(result.Code,result.Order?.Rejection is null || result.Version is null?null:new { id=result.Order.Id.Value,number=result.Order.BusinessNumber.Value,version=result.Version.OpaqueValue,replayed=result.Replayed,rejection=new { actorId=result.Order.Rejection.Actor.Value,occurredAt=result.Order.Rejection.At,reason=result.Order.Rejection.Reason } }); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    public async Task<IActionResult> DepartureReadiness(string id,DepartureReviewRequest request,CancellationToken ct)
    {
        var reader=services.GetService<SqlDepartureProposalReader>(); if(reader is null) return Result("TechnicalFailure");
        try { var mapping=(request.Reservations ?? []).Select(x=>new ReservationConsumption(x.ReservationId,Quantity(x.Amount,x.Uom))).ToArray();
            var result=await reader.ReadAsync(new(id,request.LineId,request.ExpectedVersion,request.WarehouseId,Quantity(request.Amount,request.Uom),request.OccurredAt,mapping),ct); return Result(result.Code,result.View); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    public async Task<IActionResult> DepartureWorkspace(string id, CancellationToken ct)
    {
        var reader = services.GetService<SqlDepartureProposalReader>();
        if (reader is null) return Result("TechnicalFailure");
        var result = await reader.ReadWorkspaceAsync(id, ct);
        return Result(result.Code, result.View);
    }
    public async Task<IActionResult> DeliveryWorkspace(string id, DeliveryReviewRequest? review, CancellationToken ct)
    {
        var reader = services.GetService<SqlSuccessfulDeliveryWorkspace>();
        if (reader is null) return Result("TechnicalFailure");
        var result = await reader.ReadAsync(id, review is null ? null : new DeliveryReview(review.ExpectedVersion, review.Receiver, review.OccurredAt), ct);
        return Result(result.Code, result.View);
    }
    private static MonetaryAmount? DirectPrice(DirectSalesLineRequest line) => line.Price is null && line.Currency is null ? null : new(decimal.Parse(line.Price!,NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture),new CurrencyId(line.Currency!));
    public async Task<IActionResult> DirectSalesCreate(DirectSalesCreateRequest request,bool recovery,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlDirectSalesCoordinator>(); if(coordinator is null) return Result("TechnicalFailure");
        try {
            var lines=(request.Lines ?? []).Select(x=>new DerivedSalesOrderLine(new(x.LineId),null,new(x.ProductId),Quantity(x.Amount,x.Uom),DirectPrice(x))).ToArray();
            var result=await coordinator.CreateAsync(new(request.RelationshipId),lines,request.IdempotencyKey,recovery,ct);
            return Result(result.Code,result.Order is null || result.Version is null?null:DerivedResult(result.Order,result.Version,result.Replayed));
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    public async Task<IActionResult> DirectSalesMaintain(string id,DirectSalesMaintenanceRequest request,CancellationToken ct,bool recovery=false)
    {
        var service=services.GetService<SqlDirectSalesCoordinator>(); if(service is null) return Result("TechnicalFailure");
        try {
            var order=new SalesOrderId(id); var version=new SalesOrderVersion(request.ExpectedVersion);
            var relationship=request.Action=="relationship" && request.RelationshipId is not null?new CustomerRelationshipReference(request.RelationshipId):null;
            var lineId=request.Action=="remove" && request.Line is not null?new SalesOrderLineId(request.Line.LineId):null;
            var line=request.Action=="put" && request.Line is not null?new DerivedSalesOrderLine(new(request.Line.LineId),null,new(request.Line.ProductId),Quantity(request.Line.Amount,request.Line.Uom),DirectPrice(request.Line)):null;
            var result=await service.MaintainAsync(order,version,request.IdempotencyKey ?? "",request.Action,relationship,lineId,line,recovery,ct);
            return Result(result.Code,result.Order is null || result.Version is null?null:DerivedResult(result.Order,result.Version,result.Replayed));
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    public async Task<IActionResult> RecoverDirectSalesByKey(string operation,string target,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlDirectSalesCoordinator>();if(coordinator is null)return Result("TechnicalFailure");
        var result=await coordinator.RecoverByKeyAsync(operation,target,request.IdempotencyKey,ct);
        return result.Code=="Success" && result.Order is not null && result.Version is not null ? Ok(new {order=DerivedResult(result.Order,result.Version,true),originalRequest=result.OriginalRequest}) : Result(result.Code);
    }
    public async Task<IActionResult> RecoverPlanByKey(string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct,bool closeUnused=false)
    {
        var service=services.GetService<SqlFulfillmentCreateRecovery>();if(service is null)return Result("RecoveryUnavailable");
        var result=closeUnused ? await service.CloseUnusedAsync(id,request.IdempotencyKey,ct) : await service.ReadAsync(id,request.IdempotencyKey,ct);
        services.GetService<ILogger<G12CheckpointCommands>>()?.LogInformation(
            "Fulfillment key check completed; CloseRequested={CloseRequested}, Outcome={Outcome}, TraceId={TraceId}",
            closeUnused,result.Code,System.Diagnostics.Activity.Current?.TraceId.ToString());
        if(result.Code=="NotApplied")return Ok(new {code=result.Code});
        return result.Code=="Success" && result.Plan is not null && result.Version is not null ? Ok(new {plan=PlannedResult(result.Plan,new(result.Version)),originalRequest=result.OriginalRequest,replayed=true}) : Result(result.Code);
    }
    public async Task<IActionResult> RecoverDeliveryByKey(string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct,bool closeUnused=false)
    {
        var service=services.GetService<SqlDeliveryKeyRecovery>();if(service is null)return Result("TechnicalFailure");var result=await service.ReadAsync(id,request.IdempotencyKey,ct,closeUnused);var delivery=result.Outcome?.Delivery;var document=result.Outcome?.Document;
        if(result.Code=="NotApplied")return Ok(new {code=result.Code});
        return result.Code=="Success" && delivery is not null && document is not null && result.Outcome?.Version is not null ? Ok(new {deliveryId=delivery.Id.Value,documentId=document.Id.Value,number=document.Number.Value,fulfillmentId=delivery.Fulfillment.Value,actorId=delivery.Actor.Value,receiver=delivery.Receiver,occurredAt=delivery.Occurrence,version=result.Outcome.Version.OpaqueValue,lines=delivery.Lines.Select(x=>new {lineId=x.LineId.Value,salesOrderLineId=x.SalesOrderLineId,amount=x.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value}).ToArray(),originalRequest=result.OriginalRequest,replayed=true}):Result(result.Code);
    }
    public async Task<IActionResult> RecoverDepartureByKey(string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct,bool closeUnused=false)
    {
        var service=services.GetService<SqlDepartureKeyRecovery>();if(service is null)return Result("TechnicalFailure");var result=await service.ReadAsync(id,request.IdempotencyKey,ct,closeUnused);var fact=result.Outcome?.Departure;
        if(result.Code=="NotApplied")return Ok(new {code=result.Code});
        return result.Code=="Success" && fact is not null && result.Outcome?.Version is not null ? Ok(new {departure=DepartureResultView(fact,result.Outcome.Version,true),originalRequest=result.OriginalRequest,replayed=true}):Result(result.Code);
    }
    public async Task<IActionResult> Shipment(string id,ShipmentRequest request,bool recovery,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlShipmentCoordinator>(); if(coordinator is null) return Result("TechnicalFailure");
        var result=await coordinator.ExecuteAsync(new(id,request.ExpectedVersion,request.IdempotencyKey,request.Movement,request.Carrier,request.Tracking,request.Route,request.OccurredAt),recovery,ct);
        return Result(result.Code,result.Shipment is null?null:new { shipment=result.Shipment,replayed=result.Replayed });
    }
    public async Task<IActionResult> ReadShipment(string id,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlShipmentCoordinator>(); if(coordinator is null) return Result("TechnicalFailure");
        var result=await coordinator.ReadAsync(id,ct); return result.Code=="Success"?Ok(new { shipment=result.Shipment }):Result(result.Code);
    }
    public async Task<IActionResult> RecoverShipmentByKey(string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlShipmentCoordinator>();if(coordinator is null)return Result("TechnicalFailure");
        var result=await coordinator.RecoverByKeyAsync(id,request.IdempotencyKey,ct);
        return result.Code=="Success"?Ok(new {shipment=result.Shipment,originalRequest=result.OriginalRequest,replayed=true}):Result(result.Code);
    }
    public async Task<IActionResult> FulfillmentProgress(string id,CancellationToken ct)
    {
        var reader=services.GetService<SqlFulfillmentProgressReader>(); if(reader is null) return Result("TechnicalFailure");
        var result=await reader.ReadAsync(id,ct); return Result(result.Code,result.View);
    }
    public async Task<IActionResult> ReservationPolicy(ReservationPolicyRequest? request,bool recovery,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlReservationPolicyCoordinator>(); if(coordinator is null) return Result("TechnicalFailure");
        ReservationCommandResult result;
        if(request is null) result=await coordinator.ReadAsync(ct);
        else {
            if(!Enum.TryParse<ReservationPolicy>(request.Policy,false,out var policy) || !Enum.IsDefined(policy)) return Result("InvalidInput");
            result=await coordinator.ChangeAsync(new(request.IdempotencyKey,request.ExpectedRevision,policy,request.OccurredAt),recovery,ct);
        }
        if(result.Code!="Success" || result.ResultJson is null) return Result(result.Code);
        using var document=JsonDocument.Parse(result.ResultJson);
        return Ok(new { policy=document.RootElement.Clone(),replayed=result.Replayed });
    }
    public async Task<IActionResult> Reservation(string action,string id,ReservationRequest request,bool recovery,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlReservationCoordinator>(); if(coordinator is null) return Result("TechnicalFailure");
        try {
            var command=new ReservationCommand(action,request.IdempotencyKey,id,request.LineId,request.ExpectedVersion,request.WarehouseId,Quantity(request.Amount,request.Uom),request.OccurredAt);
            var result=await coordinator.ExecuteAsync(command,recovery,ct);
            if(result.Code!="Success" || result.ResultJson is null) return Result(result.Code);
            using var document=JsonDocument.Parse(result.ResultJson);
            return Ok(new { reservation=document.RootElement.Clone(),replayed=result.Replayed });
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    public async Task<IActionResult> RecoverReservationByKey(string action,string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlReservationCoordinator>();if(coordinator is null)return Result("TechnicalFailure");
        var result=await coordinator.RecoverByKeyAsync(action,id,request.IdempotencyKey,ct);
        return result.Code=="Success"?Ok(new {reservation=result.Reservation,originalRequest=result.OriginalRequest,replayed=true}):Result(result.Code);
    }
    public async Task<IActionResult> ReadReservation(string id,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlReservationCoordinator>(); if(coordinator is null) return Result("TechnicalFailure");
        try { var view=await coordinator.ReadAsync(id,ct); return view is null ? Result("NotFound") : Ok(SqlReservationCoordinator.Present(view)); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    public async Task<IActionResult> ReadStockSituation(string warehouse,string good,CancellationToken ct)
    {
        var coordinator=services.GetService<SqlReservationCoordinator>(); if(coordinator is null) return Result("TechnicalFailure");
        try { var view=await coordinator.ReadStockAsync(warehouse,good,ct); return view is null ? Result("NotFound") : Ok(SqlReservationCoordinator.PresentStock(view)); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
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
        "MissingProductPrice" or "BusinessPrecondition" or "BusinessRuleViolation" or "DestinationUnavailable" or "InsufficientStock" or
            "ReservationConflict" or "InvalidFulfillmentState" or "InvalidOccurrence" or "InvalidReceiver" or "OverDeparture" or "WarehouseMismatch" => UnprocessableEntity(new { code }),
        "LegacyRecoveryUnavailable" => StatusCode(503,new {code}),
        "UnknownOutcome" or "PersistenceOutcomeUnknown" => StatusCode(503,new { code="UnknownOutcome" }),
        "RecoveryUnavailable" => StatusCode(503,new { code }),
        "NotApplied" => Conflict(new { code }),
        _ => StatusCode(503,new { code="TechnicalFailure" }) };
    private static Quantity Quantity(string amount,string? uom) => new(decimal.Parse(amount,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture),new(uom ?? throw new ArgumentException("Unit is required.")));
    private static bool Invalid(Exception e) => e is ArgumentException or FormatException or OverflowException;
    private static object DerivedResult(SalesOrderDraft order,SalesOrderVersion version,bool replayed) => new {
        id=order.Id.Value,number=order.BusinessNumber.Value,version=version.OpaqueValue,replayed,sourceOrderId=order.Source?.Value,
        lines=order.Lines.Select(line=>new { lineId=line.Id.Value,sourceLineId=line.SourceLineId?.Value,productId=line.Product.Value,
            quantity=new { amount=line.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=line.Quantity.Uom.Value } }).ToArray() };
    private static object AcceptedResult(CustomerOrder order,CustomerOrderVersion version,bool replayed) => new {
        id=order.Id.Value,number=order.BusinessNumber.Value,version=version.OpaqueValue,replayed,
        acceptance=new { actorId=order.Acceptance!.Actor.Value,occurredAt=order.Acceptance.At },pricing=G12AcceptancePricing.Accepted(order),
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

    private async Task<CustomerOrderLine[]> ResolveCustomerLines(CheckpointLine[] lines,CancellationToken ct)
    {
        var context=await services.GetRequiredService<IEffectiveContextAccessor>().GetAsync(ct);
        if(context?.Actor is null || context.Company is null || lines is null) throw new ArgumentException("Missing order material.");
        var authorizer=services.GetService<ISalesCreateAuthorizer>();
        if(authorizer is null || !await authorizer.CanCreateCustomerOrderAsync(context,ct)) throw new UnauthorizedAccessException();
        var products=services.GetRequiredService<Hamgam.Product.Contracts.IProductStore>();
        var result=new List<CustomerOrderLine>();
        foreach(var line in lines)
        {
            if (line is null) throw new ArgumentException("Missing order line.");
            // Expected unit is retained for receipt matching. New writes validate it
            // against Product in the serializable owner transaction.
            var product=await products.FindAsync(context.Company,new Hamgam.Product.Domain.ProductId(line.ProductOrSalesLineId),ct);
            var current=product?.Kind==Hamgam.Product.Domain.ProductKind.Good ? product.Uom?.Value : null;
            var unit=string.IsNullOrWhiteSpace(line.Uom) || line.Uom==current
                ? current ?? throw new ArgumentException("Product unit is not configured.")
                : line.Uom;
            result.Add(new(new(line.LineId),new(line.ProductOrSalesLineId),Quantity(line.Amount,unit),line.Bundle?.Snapshot()));
        }
        if (!CustomerOrderBundle.HasConsistentSnapshots(result)) throw new ArgumentException("Inconsistent bundle snapshots.");
        return result.ToArray();
    }
    [HttpPost("customer-orders")]
    public async Task<IActionResult> Create(CustomerCreateRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable");
        var service=services.GetService<CreateEmptyCustomerOrder>(); var writer=services.GetService<IAtomicCustomerOrderCreator>();
        if(service is null || writer is not CoordinatedCustomerOrderCreator { CheckpointGoodOnly:true }) return Result("TechnicalFailure");
        try {
            var lines=await ResolveCustomerLines(request.Lines,ct);
            var r=await service.ExecuteAtomicAsync(new CustomerRelationshipId(request.RelationshipId),lines,request.IdempotencyKey,writer,ct,request.Notes);
            return Result(r.Code.ToString(),r.Order is null || r.Version is null || string.IsNullOrWhiteSpace(r.Version.OpaqueValue) ? null : new { id=r.Order.Id.Value,number=r.Order.BusinessNumber.Value,version=r.Version.OpaqueValue,notes=r.Order.Notes });
        } catch(UnauthorizedAccessException) { return Result("Unauthorized"); } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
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
            var lines=request.Lines.Select(l=>l is null ? throw new ArgumentException("Missing order line.") :
                new CustomerOrderLine(new(l.LineId),new(l.ProductOrSalesLineId),Quantity(l.Amount,l.Uom),l.Bundle?.Snapshot())).ToArray();
            var result=await writer.RecoverMatchingAsync(context.Company,context.Actor,new(request.RelationshipId),lines,request.IdempotencyKey,ct,request.Notes);
            if(result.Status==AtomicOrderCreateStatus.Conflict) return Result("IdempotencyConflict");
            if(result.Status==AtomicOrderCreateStatus.LegacyRecoveryUnavailable) return Result("LegacyRecoveryUnavailable");
            if(result.Status!=AtomicOrderCreateStatus.Replayed || result.Order is null || result.Version is null || result.Order.Company!=context.Company || string.IsNullOrWhiteSpace(result.Version.OpaqueValue)) return Result("UnknownOutcome");
            return Result("Success",new { id=result.Order.Id.Value,number=result.Order.BusinessNumber.Value,version=result.Version.OpaqueValue,notes=result.Order.Notes,replayed=true });
        } catch(OperationCanceledException) { throw; }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
        catch(Exception) { return Result("UnknownOutcome"); }
    }
    public async Task<IActionResult> RecoverCreateByKey(CustomerCreateKeyRecoveryRequest request,CancellationToken ct)
    {
        var contexts=services.GetService<IEffectiveContextAccessor>();var authorizer=services.GetService<ISalesCreateAuthorizer>();var writer=services.GetService<SqlCustomerOrderCreator>();
        if(contexts is null || authorizer is null || writer is null)return Result("ContextUnavailable");
        try {
            var context=await contexts.GetAsync(ct);if(context?.Actor is null || context.Company is null)return Result("ContextUnavailable");
            if(!await authorizer.CanCreateCustomerOrderAsync(context,ct))return Result("Unauthorized");
            if(request is null || string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length>200)return Result("InvalidInput");
            return CreationKeyOutcome(await writer.RecoverByActorAndKeyAsync(context.Company,context.Actor,request.IdempotencyKey,ct),context.Actor.Value);
        } catch(OperationCanceledException){throw;} catch(Exception e) when(Invalid(e)){return Result("InvalidInput");} catch(Exception){return Result("UnknownOutcome");}
    }
    public async Task<IActionResult> CloseCreateByKey(CustomerCreateKeyClosureRequest request,CancellationToken ct)
    {
        if(string.IsNullOrWhiteSpace(request.IdempotencyKey) || request.IdempotencyKey.Length>200 ||
            string.IsNullOrWhiteSpace(request.ExpectedCompanyId) || string.IsNullOrWhiteSpace(request.ExpectedActorId))return Result("InvalidInput");
        var reconciliation=services.GetRequiredService<CustomerCreateReconciliation>();
        var outcome=await reconciliation.CloseLegacyAsync(request.IdempotencyKey,ct);
        return outcome is null?Result("Unauthorized"):CreationKeyOutcome(outcome,request.ExpectedActorId);
    }
    private IActionResult CreationKeyOutcome(AtomicOrderCreateResult result,string actor)
    {
        if(result.Status==AtomicOrderCreateStatus.Fenced)return Result("NotApplied");
        if(result.Status==AtomicOrderCreateStatus.LegacyRecoveryUnavailable)return Result("LegacyRecoveryUnavailable");
        if(result.Status!=AtomicOrderCreateStatus.Replayed || result.Order is null || result.Version is null)return Result("UnknownOutcome");
        var order=result.Order;
        return Result("Success",new {id=order.Id.Value,number=order.BusinessNumber.Value,version=result.Version.OpaqueValue,actorId=actor,relationshipId=order.Relationship.Value,notes=order.Notes,lines=order.Lines.Select(x=>new {lineId=x.Id.Value,productId=x.Product.Value,amount=x.Quantity.Amount.ToString("0.############################",CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value,bundle=x.Bundle}).ToArray(),replayed=true});
    }
    [HttpPost("customer-orders/{id}/accept")]
    public async Task<IActionResult> Accept(string id,VersionedCommand request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<CustomerOrderActions>(); if(service is null) return Result("TechnicalFailure");
        try { if(request.Pricing is null)return await RecoverAcceptance(id,request,ct); var r=await service.AcceptAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,ct,request.Pricing.Parse()); return Result(r.Code.ToString(),r.Order?.Acceptance is null || r.Version is null?null:AcceptedResult(r.Order,r.Version,r.Replayed)); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("customer-orders/{id}/recover-acceptance")]
    public async Task<IActionResult> RecoverAcceptance(string id,VersionedCommand request,CancellationToken ct,bool closeUnused=false)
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
            var result=await writer.RecoverAcceptanceAsync(context.Company,context.Actor,orderId,new(request.ExpectedVersion),request.IdempotencyKey,ct,closeUnused,request.Pricing?.Parse());
            if(result.Status==SqlMaintenanceStatus.IdempotencyConflict) return Result("IdempotencyConflict");
            if(result.Status==SqlMaintenanceStatus.InProgress) return Result("InProgress");
            if(result.Status==SqlMaintenanceStatus.RecoveryUnavailable) return Result("RecoveryUnavailable");
            if(result.Status==SqlMaintenanceStatus.NotApplied) return Result("NotApplied");
            if(result.Status==SqlMaintenanceStatus.NotFound) return Result("NotFound");
            if(result.Status!=SqlMaintenanceStatus.Replayed || result.Order is null || result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue) || result.Order.Company!=context.Company || result.Order.Id!=orderId || result.Order.State!=CustomerOrderState.Accepted) return Result("UnknownOutcome");
            if(result.Order.Acceptance is null || result.Order.Acceptance.Actor!=context.Actor) return Result("UnknownOutcome");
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
            // These original snapshots contain no originating actor evidence.
            // The current caller cannot be used to invent it retroactively.
            if(result.Status==SalesMaterialReplayStatus.Unknown) return Result("LegacyRecoveryUnavailable");
            if(result.Status==SalesMaterialReplayStatus.Replay && result.Order is not null && result.Version is not null && !string.IsNullOrWhiteSpace(result.Version.OpaqueValue) && result.Order.Company==context.Company && result.Order.Source?.Value==id && result.Order.Commitment is null) return Result("Success",DerivedResult(result.Order,result.Version,true));
            return Result("UnknownOutcome");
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
    private IActionResult PriceReplayResponse(SqlSalesPriceRecovery.Result r)=>Result(r.Code,r.Code!="Success" || r.Order is null || r.Version is null || r.OriginalRequest is null?null:new {id=r.Order.Id.Value,actorId=r.ActorId,version=r.Version,replayed=r.Replayed,originalRequest=r.OriginalRequest});
    [HttpPost("sales-orders/{id}/line-price-correlated")]
    public async Task<IActionResult> CorrelatedPrice(string id,CorrelatedSalesPriceRequest request,CancellationToken ct) {
        if(!await HasContext(ct))return Result("ContextUnavailable");var service=services.GetService<SqlSalesPriceRecovery>();if(service is null)return Result("TechnicalFailure");
        try {if((request.Amount is null)!=(request.Currency is null))return Result("InvalidInput");var price=request.Amount is null?null:new MonetaryAmount(decimal.Parse(request.Amount,NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture),new CurrencyId(request.Currency!));return PriceReplayResponse(await service.ExecuteAsync(new(id),new(request.ExpectedVersion),new(request.LineId),price,request.IdempotencyKey,ct));}catch(Exception e) when(Invalid(e)){return Result("InvalidInput");}
    }
    [HttpPost("sales-orders/{id}/recover-line-price-key")]
    public async Task<IActionResult> RecoverPriceKey(string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct) {
        if(!await HasContext(ct))return Result("ContextUnavailable");var service=services.GetService<SqlSalesPriceRecovery>();if(service is null)return Result("TechnicalFailure");try{return PriceReplayResponse(await service.RecoverAsync(new(id),request.IdempotencyKey,ct));}catch(Exception e) when(Invalid(e)){return Result("InvalidInput");}
    }
    [HttpPost("sales-orders/{id}/line-price")]
    public async Task<IActionResult> SetPrice(string id,SalesPriceRequest request,CancellationToken ct)
    {
        // Retired URL: a correlated historical result may be replayed.
        // Every new manual pricing request is rejected.
        if(string.IsNullOrWhiteSpace(request.IdempotencyKey))return Result("InvalidInput");
        return await CorrelatedPrice(id,new(request.ExpectedVersion,request.IdempotencyKey,request.LineId,request.Amount,request.Currency),ct);
    }
    [HttpPost("fulfillments")]
    public async Task<IActionResult> Plan(PlanRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<PlanFulfillment>(); if(service is null) return Result("TechnicalFailure");
        try { if(string.IsNullOrWhiteSpace(request.RequestKey) || request.Lines is null) return Result("InvalidInput"); var lines=request.Lines.Select(l=>new FulfillmentAllocation(new(l.LineId),l.ProductOrSalesLineId,Quantity(l.Amount,l.Uom))).ToArray();
            var r=await service.ExecuteWithDestinationAsync(new(request.SalesOrderId),new(request.ExpectedVersion),new(request.WarehouseId),lines,null,ct,request.RequestKey);
            services.GetService<ILogger<G12CheckpointCommands>>()?.LogInformation(
                "Fulfillment planning completed; Outcome={Outcome}, Replayed={Replayed}, TraceId={TraceId}",
                r.Code,r.Replayed,System.Diagnostics.Activity.Current?.TraceId.ToString());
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
        // Do not leave an uncorrelated material write available through the
        // earlier URL. Existing clients can migrate by supplying their key.
        if(string.IsNullOrWhiteSpace(request.IdempotencyKey))return Result("InvalidInput");
        return await CorrelatedDestination(id,new(request.ExpectedVersion,request.IdempotencyKey,request.Context,request.Locality,request.FullAddress),ct);
    }
    private IActionResult DestinationReplayResponse(DestinationReplayResult r) {
        var code=r.Status switch {SqlPlanStatus.Success=>"Success",SqlPlanStatus.Stale=>"StaleConflict",SqlPlanStatus.Rejected=>"BusinessPrecondition",SqlPlanStatus.CorrelationConflict=>"IdempotencyConflict",_=>r.Status.ToString()};
        return Result(code,r.Status!=SqlPlanStatus.Success || r.Context is null || r.Address is null?null:new {id=r.FulfillmentId,number=r.BusinessNumber,actorId=r.ActorId,expectedVersion=r.ExpectedVersion,version=r.ResultVersion,replayed=r.Replayed,recordedAt=r.RecordedAt,historyPosition=r.HistoryPosition,destination=new {contextBase64=Convert.ToBase64String(r.Context),addressBase64=Convert.ToBase64String(r.Address)},previous=r.PreviousContext is null || r.PreviousAddress is null?null:new {contextBase64=Convert.ToBase64String(r.PreviousContext),addressBase64=Convert.ToBase64String(r.PreviousAddress)}});
    }
    [HttpPost("fulfillments/{id}/destination-correlated")]
    public async Task<IActionResult> CorrelatedDestination(string id,CorrelatedDestinationRequest request,CancellationToken ct) {
        if(!await HasContext(ct))return Result("ContextUnavailable");var service=services.GetService<ChangeFulfillmentDestination>();if(service is null)return Result("TechnicalFailure");
        try {return DestinationReplayResponse(await service.ExecuteCorrelatedAsync(new(id),new(request.ExpectedVersion),CheckpointDestinationSnapshot.Create(request.Context,request.Locality,request.FullAddress),request.IdempotencyKey,ct));}catch(Exception e) when(Invalid(e)){return Result("InvalidInput");}
    }
    public async Task<IActionResult> DestinationCandidates(string? query,string? cursor,int limit,CancellationToken ct,bool includeInProgress=false,bool includeCompleted=false)
    {
        var service=services.GetService<ReadFulfillmentPlan>(); if(service is null)return Result("TechnicalFailure");
        var page=await service.ListDestinationCandidatesAsync(query,cursor,limit,ct,includeInProgress,includeCompleted);
        return Result(page.Code,page.Items is null || page.Company is null?null:new {
            items=page.Items.Select(x=>new {reference=new ResourceRef(page.Company.Value,"Fulfillment",x.Id),displayName=x.Number}).ToArray(),
            nextCursor=page.NextCursor
        });
    }

    public async Task<IActionResult> DestinationWorkspace(string id,CancellationToken ct)
    {
        var reader=services.GetService<ReadFulfillmentPlan>(); var accessor=services.GetService<IEffectiveContextAccessor>();
        if(reader is null || accessor is null)return Result("TechnicalFailure");
        try
        {
            var read=await reader.ExecuteAsync(new(id),ct);
            var plan=read.Fulfillment;
            if(plan is null || read.Version is null || read.State is null)return Result(read.Code.ToString());
            var context=await accessor.GetAsync(ct);
            if(context?.Company!=plan.Company || context?.Actor is null)return Result("ContextUnavailable");
            var current=plan.Destination is null?null:CheckpointDestinationSnapshot.ReadDisplayValue(plan.Destination);
            var planned=read.State==FulfillmentProgressState.Planned;
            var edit=services.GetService<IDestinationChangeAuthorizer>();
            var depart=services.GetService<IDepartureAuthorizer>();
            return Result("Success",new {
                reference=new ResourceRef(plan.Company.Value,"Fulfillment",plan.Id.Value),
                number=plan.BusinessNumber.Value,version=read.Version.OpaqueValue,state=read.State.ToString(),
                salesOrderId=plan.SalesOrderId,warehouseId=plan.WarehouseId,
                destinationStatus=plan.Destination is null?"Missing":current is null?"Unavailable":"Recorded",
                destination=current,recordedAt=plan.DestinationHistory.LastOrDefault()?.At,
                canEdit=planned && (plan.Destination is null || current is not null) && edit is not null && await edit.CanChangeDestinationAsync(context,ct),
                canReviewDeparture=(planned || read.State==FulfillmentProgressState.InProgress) && current is not null &&
                    depart is not null && await depart.CanDepartAsync(context,ct),
                lines=plan.Lines.Select(x=>new {id=x.Id.Value,salesOrderLineId=x.SalesOrderLineId,
                    amount=x.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value}).ToArray()
            });
        }
        catch(Exception error) when(Invalid(error)){return Result("InvalidInput");}
    }
    [HttpGet("fulfillments/{id}/destination-history")]
    public async Task<IActionResult> DestinationHistory(string id,CancellationToken ct) {
        if(!await HasContext(ct))return Result("ContextUnavailable");var service=services.GetService<ReadFulfillmentPlan>();if(service is null)return Result("TechnicalFailure");
        try {var r=await service.ExecuteAsync(new(id),ct);if(r.Fulfillment is null || r.Version is null)return Result(r.Code.ToString());
            return Result("Success",new {id=r.Fulfillment.Id.Value,salesOrderId=r.Fulfillment.SalesOrderId,version=r.Version.OpaqueValue,state=r.State?.ToString(),history=r.Fulfillment.DestinationHistory.Select((x,i)=>new {position=i,actorId=x.Actor.Value,at=x.At,contextBase64=Convert.ToBase64String(x.Current.Context.ToArray()),addressBase64=Convert.ToBase64String(x.Current.Address.ToArray())}).ToArray()});
        }catch(Exception e) when(Invalid(e)){return Result("InvalidInput");}
    }
    [HttpPost("fulfillments/{id}/recover-destination-key")]
    public async Task<IActionResult> RecoverDestinationKey(string id,CustomerCreateKeyRecoveryRequest request,CancellationToken ct) {
        if(!await HasContext(ct))return Result("ContextUnavailable");var service=services.GetService<ChangeFulfillmentDestination>();if(service is null)return Result("TechnicalFailure");
        try{var outcome=await service.RecoverCorrelatedAsync(new(id),request.IdempotencyKey,ct);
            return outcome.Status==SqlPlanStatus.TechnicalFailure?Result("RecoveryUnavailable"):DestinationReplayResponse(outcome);
        }catch(Exception e) when(Invalid(e)){return Result("InvalidInput");}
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
        quantity=new { amount=departure.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=departure.Quantity.Uom.Value },actorId=departure.Actor.Value,occurredAt=departure.OccurredAt,
        reservations=departure.Consumption.Select(x=>new {reservationId=x.ReservationId,amount=x.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value}).ToArray() };
    [HttpPost("fulfillments/{id}/recover-departure")]
    public async Task<IActionResult> RecoverDeparture(string id,DepartureRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<RecoverStockDeparture>(); if(service is null) return Result("TechnicalFailure");
        try { var mapping=(request.Reservations ?? []).Select(x=>new ReservationConsumption(x.ReservationId,Quantity(x.Amount,x.Uom))).ToArray();
            var r=await service.ExecuteAsync(new(id),new(request.LineId),new(request.ExpectedVersion),request.IdempotencyKey,request.WarehouseId,Quantity(request.Amount,request.Uom),request.OccurredAt,mapping,ct);
            return Result(r.Code.ToString(),r.Departure is null || r.Version is null || !r.Replayed?null:DepartureResultView(r.Departure,r.Version,true));
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpGet("departures/{id}")]
    public async Task<IActionResult> ReadDeparture(string id,CancellationToken ct)
    {
        var contexts=services.GetService<IEffectiveContextAccessor>(); var authorizer=services.GetService<IStockDepartureHistoryAuthorizer>(); var store=services.GetService<SqlStockDepartureStore>();
        if(contexts is null || authorizer is null || store is null) return Result("TechnicalFailure");
        try {
            var context=await contexts.GetAsync(ct); if(context?.Company is null || context.Actor is null) return Result("ContextUnavailable");
            if(!await authorizer.CanReadAsync(context,ct)) return Result("Unauthorized");
            var fact=await store.FindAsync(context.Company,new StockDepartureId(id),ct); if(fact is null) return Result("NotFound");
            return Result("Success",new { id=fact.Id.Value,fulfillmentId=fact.FulfillmentId,lineId=fact.LineId,goodId=fact.GoodId,warehouseId=fact.WarehouseId,
                quantity=new { amount=fact.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=fact.Quantity.Uom.Value },actorId=fact.Actor.Value,occurredAt=fact.OccurredAt,
                reservations=fact.Consumption.Select(x=>new { reservationId=x.ReservationId,amount=x.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value }).ToArray() });
        } catch(OperationCanceledException) { throw; } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); } catch(Exception) { return Result("TechnicalFailure"); }
    }
    [HttpPost("fulfillments/{id}/delivery")]
    public async Task<IActionResult> Deliver(string id,DeliveryRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<RecordSuccessfulDelivery>(); if(service is null) return Result("TechnicalFailure");
        try { var r=await service.ExecuteAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,request.Receiver,request.OccurredAt,ct);
            return Result(r.Code.ToString(),r.Delivery is null || r.Document is null || r.Version is null?null:new { deliveryId=r.Delivery.Id.Value,documentId=r.Document.Id.Value,number=r.Document.Number.Value,version=r.Version.OpaqueValue,replayed=r.Replayed }); }
        catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpPost("fulfillments/{id}/recover-delivery")]
    public async Task<IActionResult> RecoverDelivery(string id,DeliveryRequest request,CancellationToken ct)
    {
        if(!await HasContext(ct)) return Result("ContextUnavailable"); var service=services.GetService<RecoverSuccessfulDelivery>(); if(service is null) return Result("TechnicalFailure");
        try { var r=await service.ExecuteAsync(new(id),new(request.ExpectedVersion),request.IdempotencyKey,request.Receiver,request.OccurredAt,ct);
            return Result(r.Code.ToString(),r.Delivery is null || r.Document is null || r.Version is null || !r.Replayed?null:new { deliveryId=r.Delivery.Id.Value,documentId=r.Document.Id.Value,number=r.Document.Number.Value,version=r.Version.OpaqueValue,replayed=true });
        } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); }
    }
    [HttpGet("documents/{id}")]
    public Task<IActionResult> ReadDocument(string id,CancellationToken ct) => ReadDocumentDetail(id,false,ct);

    public Task<IActionResult> ReadDocumentByNumber(string? number,CancellationToken ct) => ReadDocumentDetail(number?.Trim() ?? "",true,ct);

    public async Task<IActionResult> ListDocuments(string? query,string? cursor,int limit,CancellationToken ct)
    {
        var contexts=services.GetService<IEffectiveContextAccessor>();
        var authorizer=services.GetService<IDeliveryHistoryAuthorizer>();
        var store=services.GetService<SqlFulfillmentPlanStore>();
        if(contexts is null || authorizer is null || store is null) return Result("TechnicalFailure");
        try {
            var context=await contexts.GetAsync(ct);
            if(context?.Company is null || context.Actor is null) return Result("ContextUnavailable");
            if(!await authorizer.CanReadAsync(context,ct)) return Result("Unauthorized");
            if(limit is <1 or >25 || query?.Length>100 || cursor?.Length>128 || query?.Any(char.IsControl)==true || cursor?.Any(char.IsControl)==true) return Result("InvalidInput");
            var rows=await store.ListDocumentsAsync(context.Company,query?.Trim(),cursor,limit+1,ct);
            return Ok(new {items=rows.Take(limit).Select(x=>new {reference=new {companyId=context.Company.Value,objectType="DeliveryDocument",id=x.Id},displayName=x.Number}),
                nextCursor=rows.Length>limit?rows[limit-1].Number:null});
        } catch(OperationCanceledException) {throw;} catch(Exception) {return Result("TechnicalFailure");}
    }

    private async Task<IActionResult> ReadDocumentDetail(string id,bool byNumber,CancellationToken ct)
    {
        var history=services.GetService<ReadDeliveryHistory>(); var contexts=services.GetService<IEffectiveContextAccessor>(); var plans=services.GetService<IFulfillmentPlanReader>(); var sales=services.GetService<SqlSalesDraftStore>(); var customers=services.GetService<ICustomerOrderReader>();
        if(history is null || contexts is null || plans is null || sales is null || customers is null) return Result("TechnicalFailure");
        try {
            if(byNumber && (string.IsNullOrWhiteSpace(id) || id.Length>100 || id.Any(char.IsControl))) return Result("InvalidInput");
            var result=byNumber?await history.ByNumberAsync(new DeliveryDocumentNumber(id),ct):await history.ByDocumentAsync(new DeliveryDocumentId(id),ct);
            if(result.Code!=DeliveryReadCode.Success || result.Delivery is null || result.Document is null) return Result(result.Code.ToString());
            var context=await contexts.GetAsync(ct); if(context?.Company is null || context.Actor is null) return Result("ContextUnavailable");
            var plan=await plans.FindAsync(context.Company,result.Delivery.Fulfillment,ct);
            if(plan.Code!=PlanFulfillmentCode.Success || plan.Fulfillment is null) return Result("TechnicalFailure");
            var source=await sales.FindAsync(context.Company,new SalesOrderId(plan.Fulfillment.SalesOrderId),ct);
            if(source.Order?.Commitment is null) return Result("TechnicalFailure");
            var customer=source.Order.Source is null ? null : await customers.FindByIdAsync(context.Company,source.Order.Source,ct);
            if(source.Order.Source is not null && (customer?.Acceptance is null || customer.Company!=context.Company)) return Result("TechnicalFailure");
            if(result.Delivery.Lines.Any(x=>!source.Order.Commitment.Lines.Any(y=>y.Id.Value==x.SalesOrderLineId))) return Result("TechnicalFailure");
            var departureAuthorizer=services.GetService<IStockDepartureHistoryAuthorizer>(); var inventory=services.GetService<SqlStockDepartureStore>();
            List<StockDeparture>? departures=null;
            if(departureAuthorizer is not null && await departureAuthorizer.CanReadAsync(context,ct))
            {
                if(inventory is null) return Result("TechnicalFailure"); departures=[];
                foreach(var line in result.Delivery.Lines)
                {
                    var facts=await inventory.ReadLineHistoryAsync(context.Company,result.Delivery.Fulfillment.Value,line.LineId.Value,ct);
                    var committed=source.Order.Commitment.Lines.Single(x=>x.Id.Value==line.SalesOrderLineId);
                    if(facts.Any(x=>x.GoodId!=committed.Product.Value || x.Quantity.Uom!=line.Quantity.Uom || x.WarehouseId!=plan.Fulfillment.WarehouseId) || facts.Sum(x=>x.Quantity.Amount)!=line.Quantity.Amount) return Result("TechnicalFailure");
                    departures.AddRange(facts);
                }
            }
            return Result("Success",new { document=new { companyId=context.Company.Value,objectType="DeliveryDocument",id=result.Document.Id.Value },businessNumber=result.Document.Number.Value,
                delivery=new { companyId=context.Company.Value,objectType="Delivery",id=result.Delivery.Id.Value },fulfillment=new { companyId=context.Company.Value,objectType="Fulfillment",id=result.Delivery.Fulfillment.Value },
                documentId=result.Document.Id.Value,number=result.Document.Number.Value,deliveryId=result.Delivery.Id.Value,
                fulfillmentId=result.Delivery.Fulfillment.Value,salesOrderId=source.Order.Id.Value,customerOrderId=source.Order.Source?.Value,
                salesOrderNumber=source.Order.BusinessNumber.Value,customerOrderNumber=customer?.BusinessNumber.Value,
                customerAcceptance=customer?.Acceptance is null?null:new { actorId=customer.Acceptance.Actor.Value,occurredAt=customer.Acceptance.At },
                commitment=new { actorId=source.Order.Commitment.Actor.Value,occurredAt=source.Order.Commitment.At },
                receiver=result.Delivery.Receiver,actorId=result.Delivery.Actor.Value,occurredAt=result.Delivery.Occurrence,
                destinationSnapshotBase64=Convert.ToBase64String(result.Delivery.Destination.Content.ToArray()),
                departures=departures?.Select(x=>new { id=x.Id.Value,lineId=x.LineId,actorId=x.Actor.Value,occurredAt=x.OccurredAt,quantity=new { amount=x.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value } }).ToArray(),
                lines=result.Delivery.Lines.Select(x=> { var committed=source.Order.Commitment.Lines.Single(y=>y.Id.Value==x.SalesOrderLineId); return new { fulfillmentLineId=x.LineId.Value,salesOrderLineId=x.SalesOrderLineId,customerOrderLineId=committed.SourceLineId?.Value,productId=committed.Product.Value,
                    quantity=new { amount=x.Quantity.Amount.ToString(CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value },price=new { amount=committed.Price.Amount.ToString(CultureInfo.InvariantCulture),currency=committed.Price.Currency.Value } }; }).ToArray() });
        } catch(OperationCanceledException) { throw; } catch(Exception e) when(Invalid(e)) { return Result("InvalidInput"); } catch(Exception) { return Result("TechnicalFailure"); }
    }
}
