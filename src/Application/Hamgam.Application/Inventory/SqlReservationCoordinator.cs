using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Security;
using Hamgam.Application.Party;
using Hamgam.Application.Fulfillment;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Inventory;

public interface IReservationAuthorizer
{
    ValueTask<bool> CanCreateAsync(IEffectiveContext context,CancellationToken ct);
    ValueTask<bool> CanReleaseAsync(IEffectiveContext context,CancellationToken ct);
    ValueTask<bool> CanReadAsync(IEffectiveContext context,CancellationToken ct);
    ValueTask<bool> CanManagePolicyAsync(IEffectiveContext context,CancellationToken ct);
}
public sealed record ReservationCommand(string Action,string Key,string Target,string? Line,string Version,string? Warehouse,Quantity Quantity,DateTimeOffset OccurredAt);
public sealed record ReservationCommandResult(string Code,string? ResultJson=null,bool Replayed=false);
public sealed record ReservationRecoveryResult(string Code,JsonElement? Reservation=null,JsonElement? OriginalRequest=null);

// The request outcome and Inventory facts commit in the same serializable transaction.
// Recovery uses the same canonical request but never performs the action.
public sealed class SqlReservationCoordinator(InventoryDbContext db,SqlStockDepartureStore inventory,IStockDepartureOwnerCoordinator owner,SqlInventoryReservationCoverage coverage,IEffectiveContextAccessor? contexts,IReservationAuthorizer? authorization)
{
    public async Task<ReservationRecoveryResult> RecoverByKeyAsync(string action,string target,string requestKey,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null)return new("ContextUnavailable");var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null)return new("ContextUnavailable");if(action is not ("create" or "release"))return new("InvalidInput");
        if(!(action=="create"?await authorization.CanCreateAsync(context,ct):await authorization.CanReleaseAsync(context,ct)))return new("Unauthorized");
        if(string.IsNullOrWhiteSpace(target) || string.IsNullOrWhiteSpace(requestKey) || requestKey.Length>200)return new("InvalidInput");
        try {
            var company=InternalIdentityKeyV1.Encode(context.Company.Value);var key=JsonSerializer.SerializeToUtf8Bytes(new[]{context.Actor.Value,requestKey});var hash=SHA256.HashData(key);
            var row=await db.ReservationRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.KeyHash==hash,ct);if(row is null)return new("UnknownOutcome");if(!row.KeyBytes.SequenceEqual(key))return new("IdempotencyConflict");
            using var original=JsonDocument.Parse(row.RequestBytes);using var outcome=JsonDocument.Parse(row.ResultJson);
            if(!original.RootElement.TryGetProperty("Action",out var originalAction) || originalAction.GetString()!=action || !original.RootElement.TryGetProperty("Target",out var originalTarget) || originalTarget.GetString()!=target || !outcome.RootElement.TryGetProperty("companyId",out var outcomeCompany) || outcomeCompany.GetString()!=context.Company.Value || !outcome.RootElement.TryGetProperty(action=="create"?"fulfillmentId":"id",out var outcomeTarget) || outcomeTarget.GetString()!=target)return new("UnknownOutcome");
            return new("Success",outcome.RootElement.Clone(),original.RootElement.Clone());
        }catch(OperationCanceledException){throw;}catch(ArgumentException){return new("InvalidInput");}catch(Exception){return new("TechnicalFailure");}
    }
    public async Task<ReservationCommandResult> ExecuteAsync(ReservationCommand command,bool recovery=false,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null) return new("ContextUnavailable");
        IEffectiveContext? context;
        try { context=await contexts.GetAsync(ct); }
        catch(OperationCanceledException) { throw; } catch(Exception) { return new("ContextUnavailable"); }
        if(context?.Company is null || context.Actor is null) return new("ContextUnavailable");
        if(command is null || command.Action is not ("create" or "release") || string.IsNullOrWhiteSpace(command.Key) || command.Key.Length>200 ||
           string.IsNullOrWhiteSpace(command.Target) || string.IsNullOrWhiteSpace(command.Version) || command.Quantity is null || command.Quantity.Amount<=0 || command.OccurredAt==default ||
           (command.Action=="create" && (string.IsNullOrWhiteSpace(command.Line) || string.IsNullOrWhiteSpace(command.Warehouse)))) return new("InvalidInput");
        try {
            if(!(command.Action=="create" ? await authorization.CanCreateAsync(context,ct) : await authorization.CanReleaseAsync(context,ct))) return new("Unauthorized");
            var key=JsonSerializer.SerializeToUtf8Bytes(new[] { context.Actor.Value,command.Key });
            var request=JsonSerializer.SerializeToUtf8Bytes(new { command.Action,command.Target,command.Line,command.Version,command.Warehouse,amount=command.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=command.Quantity.Uom.Value,occurredAt=command.OccurredAt.ToUniversalTime().ToString("O",CultureInfo.InvariantCulture) });
            var company=InternalIdentityKeyV1.Encode(context.Company.Value); var hash=SHA256.HashData(key); var committing=false;
            try {
                await using var transaction=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
                var sql=transaction.GetDbTransaction();
                var previous=await db.ReservationRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.KeyHash==hash,ct);
                if(previous is not null) return !previous.KeyBytes.SequenceEqual(key) || !previous.RequestBytes.SequenceEqual(request) ? new("IdempotencyConflict") : new("Success",previous.ResultJson,true);
                if(recovery) return new("UnknownOutcome");
                InventoryReservationView result;
                if(command.Action=="create") {
                    var fulfillment=new FulfillmentId(command.Target); var line=new FulfillmentLineId(command.Line!); var version=new FulfillmentVersion(command.Version);
                    await using var fulfillmentDb=new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().UseSqlServer(sql.Connection!).Options);
                    await fulfillmentDb.Database.UseTransactionAsync(sql,ct);
                    if(await new SqlFulfillmentPlanStore(fulfillmentDb).ReadForDepartureAsync(sql,context.Company,fulfillment,line,version.OpaqueValue,command.Warehouse,ct) is null) return new("NotFound");
                    if(!await coverage.IsAuthoritativeAsync(sql,context.Company,fulfillment,ct)) return new("TechnicalFailure");
                    var facts=await owner.LoadAsync(sql,context.Company,fulfillment,line,version,ct);
                    if(facts is null) return new("NotFound");
                    if(!facts.Executable || facts.WarehouseId!=command.Warehouse || facts.Allocated.Uom!=command.Quantity.Uom || facts.Departed.Uom!=command.Quantity.Uom || facts.Departed.Amount>facts.Allocated.Amount) return new("BusinessPrecondition");
                    result=await inventory.CreateReservationAsync(sql,context.Company,Guid.NewGuid().ToString("N"),fulfillment.Value,line.Value,facts.WarehouseId,facts.GoodId,command.Quantity,new(facts.Allocated.Amount-facts.Departed.Amount,command.Quantity.Uom),context.Actor,command.OccurredAt,ct);
                } else {
                    result=await inventory.ReleaseReservationAsync(sql,context.Company,command.Target,command.Version,command.Quantity,context.Actor,command.OccurredAt,ct);
                }
                var json=JsonSerializer.Serialize(Present(result),new JsonSerializerOptions(JsonSerializerDefaults.Web));
                db.ReservationRequests.Add(new() { Company=company,KeyHash=hash,KeyBytes=key,RequestBytes=request,ResultJson=json });
                await db.SaveChangesAsync(ct); committing=true; await transaction.CommitAsync(ct);
                return new("Success",json);
            } catch(DbUpdateConcurrencyException) when(!committing) { return new("StaleConflict"); }
            catch(StaleFulfillmentVersionException) when(!committing) { return new("StaleConflict"); }
            catch(OperationCanceledException) when(!committing) { throw; }
            catch(InvalidOperationException) when(!committing) { return new("BusinessPrecondition"); }
            catch(Exception) { return new(committing?"UnknownOutcome":"TechnicalFailure"); }
            finally { db.ChangeTracker.Clear(); }
        } catch(OperationCanceledException) { throw; } catch(ArgumentException) { return new("InvalidInput"); } catch(Exception) { return new("TechnicalFailure"); }
    }
    public async Task<InventoryReservationView?> ReadAsync(string id,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null) return null;
        var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null || !await authorization.CanReadAsync(context,ct)) return null;
        return await inventory.ReadReservationAsync(context.Company,id,ct);
    }
    public async Task<InventoryStockSituation?> ReadStockAsync(string warehouse,string good,CancellationToken ct=default)
    {
        if(contexts is null || authorization is null) return null;
        var context=await contexts.GetAsync(ct);
        if(context?.Company is null || context.Actor is null || !await authorization.CanReadAsync(context,ct)) return null;
        return await inventory.ReadStockSituationAsync(context.Company,warehouse,good,ct);
    }
    public static object PresentStock(InventoryStockSituation stock)
    {
        static object Amount(Quantity value)=>new { amount=value.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=value.Uom.Value };
        return new { onHand=Amount(stock.OnHand),activeReserved=Amount(stock.ActiveReserved),reservable=Amount(stock.Reservable),reservations=stock.Reservations.Select(Present).ToArray() };
    }
    public static object Present(InventoryReservationView view)
    {
        static object Amount(Quantity value)=>new { amount=value.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=value.Uom.Value };
        return new { id=view.Id,companyId=view.Company.Value,fulfillmentId=view.Fulfillment,lineId=view.Line,warehouseId=view.Warehouse,goodId=view.Good,
            original=Amount(view.Original),consumed=Amount(view.Consumed),released=Amount(view.Released),remaining=Amount(view.Remaining),
            createdBy=view.CreatedBy.Value,view.CreatedAt,view.Version,history=view.History.Select(x=>new { kind=x.IsConsumption?"Consumed":"Released",x.DepartureId,quantity=Amount(x.Quantity),actorId=x.Actor.Value,x.At }).ToArray() };
    }
}
