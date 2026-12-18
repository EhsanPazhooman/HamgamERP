using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Application.Sales;
using Hamgam.Application.Inventory;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Sales.Domain;

namespace Hamgam.Application.Fulfillment;

public sealed record FulfillmentPlanningOwnerFacts(SalesOrderDraft Order, SalesOrderVersion Version, FulfillmentId Id, IReadOnlyList<PlanningCapacity> Capacity);
// The binding must use the supplied transaction and hold Sales commitment, executable
// remaining, all open Fulfillment allocations and Warehouse validity through commit.
// The Fulfillment store reserves its own number in that same transaction.
public interface IFulfillmentPlanningOwnerCoordinator
{
    Task<FulfillmentPlanningOwnerFacts?> ForCreateAsync(DbTransaction tx,CompanyId company,ActorId actor,SalesOrderId source,SalesOrderVersion version,CancellationToken ct);
    Task<FulfillmentMaintenanceFacts?> ForMaintenanceAsync(DbTransaction tx,CompanyId company,ActorId actor,PlannedFulfillment plan,CancellationToken ct);
    Task<bool> ValidateAsync(DbTransaction tx,CompanyId company,PlannedFulfillment plan,CancellationToken ct);
}
// The Inventory and Warehouse owners must verify current reservations and target
// warehouse under this transaction and keep those facts valid through commit.
public interface IFulfillmentWarehouseChangeGuard
{
    Task<bool> ValidateAsync(DbTransaction tx,CompanyId company,PlannedFulfillment before,PlannedFulfillment after,CancellationToken ct);
}
// Null from Begin means a new request. Any replay/conflict/in-progress result
// is supplied by the approved owner implementation. Begin may acquire only its
// replay lock; it must not acquire business-owner locks. Release and Complete
// enlist in the same transaction and preserve the original outcome and version.
public interface IFulfillmentCancellationCoordinator
{
    Task<CancelFulfillmentResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string reason,CancellationToken ct);
    Task<CancellationInventoryEvidence?> ReleaseReservationsAsync(DbTransaction tx,CompanyId company,ActorId actor,PlannedFulfillment fulfillment,CancellationToken ct);
    Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string reason,PlannedFulfillment outcome,FulfillmentVersion resultVersion,CancellationToken ct);
}
// All facts, replay and number ownership must be established in the supplied transaction.
// ValidateAsync must verify the destination snapshot, Product provenance, and that
// Inventory departure storage is complete and authoritative for this Fulfillment.
public sealed record FulfillmentDeliveryOwnerMaterial(DeliveryOwnerFacts Facts);
public interface IFulfillmentDeliveryCoordinator
{
    Task<DeliveryResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string receiver,DateTimeOffset occurrence,CancellationToken ct);
    Task<FulfillmentDeliveryOwnerMaterial?> LoadAsync(DbTransaction tx,CompanyId company,ActorId actor,PlannedFulfillment plan,CancellationToken ct);
    Task<bool> ValidateAsync(DbTransaction tx,CompanyId company,PlannedFulfillment plan,SuccessfulDelivery delivery,CancellationToken ct);
    Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string receiver,DateTimeOffset occurrence,SqlDeliveryMaterial material,FulfillmentVersion resultVersion,CancellationToken ct);
}
public interface IFulfillmentPlanReader
{
    ValueTask<PlanFulfillmentResult> FindAsync(CompanyId company,FulfillmentId id,CancellationToken ct);
}
public interface IDestinationChangeAuthorizer { ValueTask<bool> CanChangeDestinationAsync(IEffectiveContext context,CancellationToken ct); }
public sealed class ChangeFulfillmentDestination(IEffectiveContextAccessor? contexts,IDestinationChangeAuthorizer? authorizer,SqlFulfillmentPlanStore? store,TimeProvider clock,IFulfillmentDestinationCompleteness? completeness=null)
{
    public async ValueTask<PlanFulfillmentResult> ExecuteAsync(FulfillmentId? id,FulfillmentVersion? version,FulfillmentDestination? destination,CancellationToken ct=default)
    {
        if(contexts is null) return new(PlanFulfillmentCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context=await contexts.GetAsync(ct);
            if(context?.Actor is null || context.Company is null) return new(PlanFulfillmentCode.ContextUnavailable);
            if(authorizer is null || !await authorizer.CanChangeDestinationAsync(context,ct)) return new(PlanFulfillmentCode.Unauthorized);
        }
        catch(OperationCanceledException) { throw; }
        catch(Exception) { return new(PlanFulfillmentCode.TechnicalFailure); }
        if(id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || destination is null) return new(PlanFulfillmentCode.InvalidInput);
        if(store is null || clock is null || completeness is null) return new(PlanFulfillmentCode.TechnicalFailure);
        try { if(await completeness.IsCompleteAsync(destination,ct)!=true) return new(PlanFulfillmentCode.InvalidInput);
            return SqlFulfillmentPlanBinding.Map(await store.ChangeDestinationAsync(context.Company,id,version.OpaqueValue,destination,context.Actor,clock.GetUtcNow(),ct),null); }
        catch(OperationCanceledException) { throw; }
        catch(Exception) { return new(PlanFulfillmentCode.UnknownOutcome); }
    }
    public async Task<DestinationReplayResult> ExecuteCorrelatedAsync(FulfillmentId? id,FulfillmentVersion? version,FulfillmentDestination? destination,string? key,CancellationToken ct=default)
    {
        try { var context=contexts is null?null:await contexts.GetAsync(ct);
            if(context?.Actor is null || context.Company is null)return new(SqlPlanStatus.ContextUnavailable);
            if(authorizer is null || !await authorizer.CanChangeDestinationAsync(context,ct))return new(SqlPlanStatus.Unauthorized);
            if(id is null || version is null || string.IsNullOrWhiteSpace(version.OpaqueValue) || destination is null || string.IsNullOrWhiteSpace(key) || key.Length>200)return new(SqlPlanStatus.InvalidInput);
            if(store is null || completeness is null)return new(SqlPlanStatus.TechnicalFailure);
            if(await completeness.IsCompleteAsync(destination,ct)!=true)return new(SqlPlanStatus.InvalidInput);
            return await store.ChangeDestinationCorrelatedAsync(context.Company,id,version.OpaqueValue,destination,context.Actor,key,clock.GetUtcNow(),ct);
        } catch(OperationCanceledException){throw;} catch(Exception){return new(SqlPlanStatus.UnknownOutcome);}
    }
    public async Task<DestinationReplayResult> RecoverCorrelatedAsync(FulfillmentId? id,string? key,CancellationToken ct=default)
    {
        try {var context=contexts is null?null:await contexts.GetAsync(ct);
            if(context?.Actor is null || context.Company is null)return new(SqlPlanStatus.ContextUnavailable);
            if(authorizer is null || !await authorizer.CanChangeDestinationAsync(context,ct))return new(SqlPlanStatus.Unauthorized);
            if(id is null || string.IsNullOrWhiteSpace(key) || key.Length>200)return new(SqlPlanStatus.InvalidInput);
            if(store is null)return new(SqlPlanStatus.TechnicalFailure);
            return await store.RecoverDestinationAsync(context.Company,context.Actor,id,key,ct);
        } catch(OperationCanceledException){throw;} catch(Exception){return new(SqlPlanStatus.UnknownOutcome);}
    }
    public async ValueTask<PlanFulfillmentResult> RecoverAsync(FulfillmentId? id,FulfillmentDestination? expected,CancellationToken ct=default)
    {
        if(contexts is null) return new(PlanFulfillmentCode.ContextUnavailable);
        try {
            var context=await contexts.GetAsync(ct);
            if(context?.Actor is null || context.Company is null) return new(PlanFulfillmentCode.ContextUnavailable);
            if(authorizer is null || !await authorizer.CanChangeDestinationAsync(context,ct)) return new(PlanFulfillmentCode.Unauthorized);
            if(id is null || expected is null) return new(PlanFulfillmentCode.InvalidInput);
            // Current destination equality is not evidence that this actor's
            // original request committed: another request may have written the
            // same snapshot, and this legacy contract carries no request key or
            // original version. Never turn current state into replay evidence.
            return new(PlanFulfillmentCode.UnknownOutcome);
        } catch(OperationCanceledException) { throw; } catch(Exception) { return new(PlanFulfillmentCode.TechnicalFailure); }
    }
}

// Public application read applies the same trusted Company and read authorization
// as the other Fulfillment visibility operations.
public sealed record FulfillmentDestinationPage(string Code, CompanyId? Company = null, FulfillmentDestinationOption[]? Items = null, string? NextCursor = null);

public sealed class ReadFulfillmentPlan(IEffectiveContextAccessor? contexts, IFulfillmentProgressAuthorizer? authorizer, IFulfillmentPlanReader? reader,
    SqlFulfillmentPlanStore? catalog = null)
{
    public async Task<FulfillmentDestinationPage> ListDestinationCandidatesAsync(string? prefix, string? cursor, int limit, CancellationToken ct, bool includeInProgress = false, bool includeCompleted = false)
    {
        if (limit is < 1 or > 25 || prefix?.Length > 100 || cursor?.Length > 128) return new("InvalidInput");
        try
        {
            var context = contexts is null ? null : await contexts.GetAsync(ct);
            if (context?.Company is null || context.Actor is null) return new("ContextUnavailable");
            if (authorizer is null || !await authorizer.CanReadAsync(context, ct)) return new("Unauthorized");
            if (catalog is null) return new("TechnicalFailure");
            var rows = await catalog.ListPlannedAsync(context.Company, prefix?.Trim(), cursor, limit + 1, ct, includeInProgress, includeCompleted);
            return rows.Length > limit
                ? new("Success", context.Company, rows[..limit], rows[limit - 1].Number)
                : new("Success", context.Company, rows);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new("TechnicalFailure"); }
    }

    public async ValueTask<PlanFulfillmentResult> ExecuteAsync(FulfillmentId? id, CancellationToken ct = default)
    {
        if (contexts is null) return new(PlanFulfillmentCode.ContextUnavailable);
        IEffectiveContext? context;
        try
        {
            context = await contexts.GetAsync(ct);
            if (context?.Actor is null || context.Company is null) return new(PlanFulfillmentCode.ContextUnavailable);
            if (authorizer is null || !await authorizer.CanReadAsync(context, ct)) return new(PlanFulfillmentCode.Unauthorized);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(PlanFulfillmentCode.TechnicalFailure); }
        if (id is null) return new(PlanFulfillmentCode.InvalidInput);
        if (reader is null) return new(PlanFulfillmentCode.TechnicalFailure);
        try
        {
            var result = await reader.FindAsync(context.Company, id, ct);
            if (result.Code != PlanFulfillmentCode.Success) return new(result.Code);
            if (result.Fulfillment is null || result.Fulfillment.Company != context.Company || result.Fulfillment.Id != id)
                return new(PlanFulfillmentCode.NotFound);
            if (result.Version is null || string.IsNullOrWhiteSpace(result.Version.OpaqueValue)) return new(PlanFulfillmentCode.TechnicalFailure);
            return result;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { return new(PlanFulfillmentCode.TechnicalFailure); }
    }
}

// Explicit binding, not registered until the authoritative coordinator and security exist.
public sealed class SqlFulfillmentPlanBinding(SqlFulfillmentPlanStore store,IFulfillmentPlanningOwnerCoordinator? coordinator=null,IFulfillmentWarehouseChangeGuard? warehouseGuard=null,IFulfillmentCancellationCoordinator? cancellationCoordinator=null,IFulfillmentDeliveryCoordinator? deliveryCoordinator=null,SqlInventoryReservationCoverage? inventoryCoverage=null) : IPlanFulfillmentTransaction,ICorrelatedPlanFulfillmentTransaction,IMaintainFulfillmentTransaction,IFulfillmentPlanReader,IWarehouseChangeTransaction,ICancelFulfillmentTransaction,IDeliveryTransaction,IDeliveryHistoryReader
{
    public async ValueTask<DeliveryResult> ExecuteAsync(CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string receiver,DateTimeOffset occurrence,Func<DeliveryOwnerFacts,CancellationToken,ValueTask<DeliveryResult>> decide,CancellationToken ct)
    {
        if(deliveryCoordinator is null) return new(DeliveryCode.TechnicalFailure);
        DeliveryResult? rejected=null;
        var result=await store.DeliverAsync(company,id,version.OpaqueValue,
            async (tx,token)=> { rejected=await deliveryCoordinator.BeginAsync(tx,company,actor,id,version,key,receiver,occurrence,token); return rejected is null; },
            async (tx,plan,token)=> {
                var owner=await deliveryCoordinator.LoadAsync(tx,company,actor,plan,token);
                if(owner is null) { rejected=new(DeliveryCode.TechnicalFailure); return null; }
                var number=await store.ReserveDocumentNumberAsync(tx,company,token);
                var outcome=await decide(owner.Facts with { NewDocumentNumber=number.Number },token);
                if(outcome.Code!=DeliveryCode.Success || outcome.Delivery is null || outcome.Document is null || !outcome.Completed) { rejected=outcome.Code==DeliveryCode.Success?new(DeliveryCode.UnknownOutcome):new(outcome.Code); return null; }
                if(outcome.Delivery.Actor!=actor || !await deliveryCoordinator.ValidateAsync(tx,company,plan,outcome.Delivery,token)) { rejected=new(DeliveryCode.BusinessPrecondition); return null; }
                return new SqlDeliveryMaterial(outcome.Delivery,outcome.Document,number.NumberKeyHash);
            },
            async (tx,material,resultVersion,token)=>await deliveryCoordinator.CompleteAsync(tx,company,actor,id,version,key,receiver,occurrence,material,new(resultVersion),token),ct);
        return result.Status switch {
            SqlPlanStatus.Success when result.Material is not null && !string.IsNullOrWhiteSpace(result.Version)=>new(DeliveryCode.Success,result.Material.Delivery,result.Material.Document,new(result.Version),Completed:true),
            SqlPlanStatus.NotFound=>new(DeliveryCode.NotFound),SqlPlanStatus.Stale=>new(DeliveryCode.StaleConflict),
            SqlPlanStatus.Rejected=>rejected??new(DeliveryCode.BusinessPrecondition),SqlPlanStatus.TechnicalFailure=>new(DeliveryCode.TechnicalFailure),_=>new(DeliveryCode.UnknownOutcome) };
    }
    public async ValueTask<DeliveryHistoryFacts?> ByFulfillmentAsync(CompanyId c,FulfillmentId id,CancellationToken ct) => History(await store.FindDeliveryForFulfillmentAsync(c,id,ct));
    public async ValueTask<DeliveryHistoryFacts?> ByDeliveryAsync(CompanyId c,DeliveryId id,CancellationToken ct) => History(await store.FindDeliveryAsync(c,id.Value,false,ct));
    public async ValueTask<DeliveryHistoryFacts?> ByDocumentAsync(CompanyId c,DeliveryDocumentId id,CancellationToken ct) => History(await store.FindDeliveryAsync(c,id.Value,true,ct));
    public ValueTask<DeliveryHistoryFacts?> ByNumberAsync(CompanyId c,DeliveryDocumentNumber number,CancellationToken ct) => throw new NotSupportedException("Delivery Document number matching is not approved.");
    private static DeliveryHistoryFacts? History(SqlDeliveryMaterial? material)=>material is null ? null : new(material.Delivery,material.Document);
    public async ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company,ActorId actor,SalesOrderId source,SalesOrderVersion expectedSourceVersion,
        Func<SalesOrderDraft,PlanAllocation,CancellationToken,ValueTask<PlanFulfillmentResult>> decide,CancellationToken ct)
        => await CreateAsync(company,actor,source,expectedSourceVersion,null,decide,ct);
    public async ValueTask<PlanFulfillmentResult> ExecuteCorrelatedAsync(CompanyId company,ActorId actor,SalesOrderId source,SalesOrderVersion version,FulfillmentCreateCorrelation correlation,
        Func<SalesOrderDraft,PlanAllocation,CancellationToken,ValueTask<PlanFulfillmentResult>> decide,CancellationToken ct)
        => await CreateAsync(company,actor,source,version,correlation,decide,ct);
    public async ValueTask<PlanFulfillmentResult> RecoverAsync(CompanyId company,FulfillmentCreateCorrelation correlation,CancellationToken ct)
        => Map(await store.RecoverCreateAsync(company,correlation,ct),null);
    private async ValueTask<PlanFulfillmentResult> CreateAsync(CompanyId company,ActorId actor,SalesOrderId source,SalesOrderVersion expectedSourceVersion,FulfillmentCreateCorrelation? correlation,
        Func<SalesOrderDraft,PlanAllocation,CancellationToken,ValueTask<PlanFulfillmentResult>> decide,CancellationToken ct)
    {
        if(coordinator is null) return new(PlanFulfillmentCode.TechnicalFailure);
        PlanFulfillmentResult? rejected=null;
        var result=await store.CreateAsync(company,source.Value,async (tx,token)=>
        {
            var facts=await coordinator.ForCreateAsync(tx,company,actor,source,expectedSourceVersion,token);
            if(facts is null || facts.Order.Company!=company || facts.Order.Id!=source) { rejected=new(PlanFulfillmentCode.NotFound); return null; }
            if(facts.Version!=expectedSourceVersion) { rejected=new(PlanFulfillmentCode.StaleConflict); return null; }
            var number=await store.ReserveNumberAsync(tx,company,token);
            var outcome=await decide(facts.Order,new PlanAllocation(facts.Id,number.Number,facts.Capacity),token);
            if(outcome.Code!=PlanFulfillmentCode.Success || outcome.Fulfillment is null) { rejected=outcome.Code==PlanFulfillmentCode.Success?new(PlanFulfillmentCode.UnknownOutcome):new(outcome.Code); return null; }
            if(!await coordinator.ValidateAsync(tx,company,outcome.Fulfillment,token)) { rejected=new(PlanFulfillmentCode.BusinessPrecondition); return null; }
            return new FulfillmentPlanCreation(outcome.Fulfillment,number.NumberKeyHash);
        },ct,correlation,inventoryCoverage is null ? null : async (tx,plan,token)=>await inventoryCoverage.EstablishAsync(tx,company,plan.Id,token));
        return Map(result,rejected);
    }
    public async ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,
        Func<PlannedFulfillment,FulfillmentMaintenanceFacts,CancellationToken,ValueTask<PlanFulfillmentResult>> change,CancellationToken ct)
    {
        if(coordinator is null) return new(PlanFulfillmentCode.TechnicalFailure);
        PlanFulfillmentResult? rejected=null;
        var result=await store.MaintainAsync(company,id,version.OpaqueValue,async (tx,plan,token)=>
        {
            var facts=await coordinator.ForMaintenanceAsync(tx,company,actor,plan,token);
            if(facts is null) { rejected=new(PlanFulfillmentCode.TechnicalFailure); return null; }
            var outcome=await change(plan,facts,token);
            if(outcome.Code!=PlanFulfillmentCode.Success || outcome.Fulfillment is null) { rejected=outcome.Code==PlanFulfillmentCode.Success?new(PlanFulfillmentCode.UnknownOutcome):new(outcome.Code); return null; }
            if(!await coordinator.ValidateAsync(tx,company,outcome.Fulfillment,token)) { rejected=new(PlanFulfillmentCode.BusinessPrecondition); return null; }
            return outcome.Fulfillment;
        },ct);
        return Map(result,rejected);
    }
    public async ValueTask<CancelFulfillmentResult> ExecuteAsync(CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string reason,
        Func<PlannedFulfillment,bool,CancellationInventoryEvidence?,CancellationToken,ValueTask<CancelFulfillmentResult>> decide,CancellationToken ct)
    {
        if(cancellationCoordinator is null) return new(CancelFulfillmentCode.TechnicalFailure);
        CancelFulfillmentResult? rejected=null;
        var result=await store.CancelAsync(company,id,version.OpaqueValue,
            async (tx,token)=> { rejected=await cancellationCoordinator.BeginAsync(tx,company,actor,id,version,key,reason,token); return rejected is null; },
            async (tx,before,token)=>
            {
                var inventory=await cancellationCoordinator.ReleaseReservationsAsync(tx,company,actor,before,token);
                var outcome=await decide(before,true,inventory,token);
                if(outcome.Code!=CancelFulfillmentCode.Success || outcome.Fulfillment?.Cancellation is null) { rejected=outcome.Code==CancelFulfillmentCode.Success?new(CancelFulfillmentCode.UnknownOutcome):new(outcome.Code); return null; }
                if(outcome.Fulfillment.Cancellation.Actor!=actor || outcome.Fulfillment.Cancellation.Reason!=reason) { rejected=new(CancelFulfillmentCode.TechnicalFailure); return null; }
                return outcome.Fulfillment;
            },
            async (tx,outcome,resultVersion,token)=>await cancellationCoordinator.CompleteAsync(tx,company,actor,id,version,key,reason,outcome,new(resultVersion),token),ct);
        return result.Status switch {
            SqlPlanStatus.Success when result.Plan is not null && !string.IsNullOrWhiteSpace(result.Version)=>new(CancelFulfillmentCode.Success,result.Plan,new(result.Version)),
            SqlPlanStatus.NotFound=>new(CancelFulfillmentCode.NotFound), SqlPlanStatus.Stale=>new(CancelFulfillmentCode.StaleConflict),
            SqlPlanStatus.Rejected=>rejected??new(CancelFulfillmentCode.BusinessPrecondition), SqlPlanStatus.TechnicalFailure=>new(CancelFulfillmentCode.TechnicalFailure),
            _=>new(CancelFulfillmentCode.UnknownOutcome) };
    }
    public async ValueTask<PlanFulfillmentResult> FindAsync(CompanyId company,FulfillmentId id,CancellationToken ct)=>Map(await store.FindAsync(company,id,ct),null);
    public async ValueTask<PlanFulfillmentResult> ExecuteAsync(CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,
        Func<PlannedFulfillment,bool,CancellationToken,ValueTask<PlanFulfillmentResult>> change,CancellationToken ct)
    {
        if(warehouseGuard is null) return new(PlanFulfillmentCode.TechnicalFailure);
        PlanFulfillmentResult? rejected=null;
        var result=await store.ChangeWarehouseAsync(company,id,version.OpaqueValue,async (tx,before,token)=>
        {
            var outcome=await change(before,true,token);
            if(outcome.Code!=PlanFulfillmentCode.Success || outcome.Fulfillment is null) { rejected=outcome.Code==PlanFulfillmentCode.Success?new(PlanFulfillmentCode.UnknownOutcome):new(outcome.Code); return null; }
            var after=outcome.Fulfillment;
            if(after.WarehouseHistory.Count>before.WarehouseHistory.Count && after.WarehouseHistory[^1].Actor!=actor) { rejected=new(PlanFulfillmentCode.TechnicalFailure); return null; }
            if(!await warehouseGuard.ValidateAsync(tx,company,before,after,token)) { rejected=new(PlanFulfillmentCode.BusinessPrecondition); return null; }
            return after;
        },ct);
        return Map(result,rejected);
    }
    internal static PlanFulfillmentResult Map(SqlPlanResult result,PlanFulfillmentResult? rejected)=>result.Status switch
    {
        SqlPlanStatus.Success when result.Plan is not null && !string.IsNullOrWhiteSpace(result.Version)=>new(PlanFulfillmentCode.Success,result.Plan,new(result.Version),result.State switch { FulfillmentStoredState.Planned=>FulfillmentProgressState.Planned,FulfillmentStoredState.InProgress=>FulfillmentProgressState.InProgress,FulfillmentStoredState.Completed=>FulfillmentProgressState.Completed,FulfillmentStoredState.Cancelled=>FulfillmentProgressState.Cancelled,_=>null },result.Replayed),
        SqlPlanStatus.NotFound=>new(PlanFulfillmentCode.NotFound), SqlPlanStatus.Stale=>new(PlanFulfillmentCode.StaleConflict),
        SqlPlanStatus.Rejected=>rejected??new(PlanFulfillmentCode.BusinessPrecondition), SqlPlanStatus.CorrelationConflict=>new(PlanFulfillmentCode.CorrelationConflict), SqlPlanStatus.TechnicalFailure=>new(PlanFulfillmentCode.TechnicalFailure),
        SqlPlanStatus.InProgress=>new(PlanFulfillmentCode.InProgress), SqlPlanStatus.NotApplied=>new(PlanFulfillmentCode.NotApplied),
        _=>new(PlanFulfillmentCode.UnknownOutcome)
    };
}
