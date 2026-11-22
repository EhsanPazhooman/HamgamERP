using System;
using System.Data;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Inventory;
using Hamgam.Application.Party;
using Hamgam.Application.Sales;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Inventory.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Fulfillment;

public interface IShipmentAuthorizer { ValueTask<bool> CanRecordAsync(IEffectiveContext context,CancellationToken ct); ValueTask<bool> CanReadAsync(IEffectiveContext context,CancellationToken ct); }
public sealed record ShipmentCommand(string FulfillmentId,string ExpectedVersion,string Key,string Movement,string? Carrier,string? Tracking,string? Route,DateTimeOffset OccurredAt);
public sealed record ShipmentView(string Id,string FulfillmentId,string WarehouseId,string ActorId,DateTimeOffset OccurredAt,string Movement,string? Carrier,string? Tracking,string? Route,string Version);
public sealed record ShipmentResult(string Code,ShipmentView? Shipment=null,bool Replayed=false);
public sealed record ShipmentRecoveryResult(string Code,ShipmentView? Shipment=null,JsonElement? OriginalRequest=null);

public sealed class SqlShipmentCoordinator(FulfillmentDbContext db,SqlInventoryReservationCoverage coverage,ISalesDraftReferenceValidator references,IEffectiveContextAccessor? contexts,IShipmentAuthorizer? authorizer)
{
    private static byte[] Key(string value)=>InternalIdentityKeyV1.Encode(value);
    private static ShipmentView View(FulfillmentShipmentRow row,byte[] version)=>new(InternalIdentityKeyV1.Decode(row.Id),InternalIdentityKeyV1.Decode(row.FulfillmentId),InternalIdentityKeyV1.Decode(row.Warehouse),InternalIdentityKeyV1.Decode(row.Actor),row.OccurredAt,row.Movement,row.Carrier,row.Tracking,row.Route,Convert.ToBase64String(version));
    // Read-only correlation against the owner transaction's original replay evidence.
    // The request key is actor-scoped, and the immutable result must independently
    // corroborate both actor and target before any original material is returned.
    public async Task<ShipmentRecoveryResult> RecoverByKeyAsync(string fulfillmentId,string requestKey,CancellationToken ct=default)
    {
        if(contexts is null || authorizer is null)return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct);
        if(context?.Actor is null || context.Company is null)return new("ContextUnavailable");
        if(!await authorizer.CanRecordAsync(context,ct))return new("Unauthorized");
        if(string.IsNullOrWhiteSpace(requestKey) || requestKey.Length>200)return new("InvalidInput");
        try {
            var company=Key(context.Company.Value);var target=Key(fulfillmentId);var actor=Key(context.Actor.Value);
            var key=JsonSerializer.SerializeToUtf8Bytes(new[]{context.Actor.Value,requestKey});var hash=SHA256.HashData(key);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var previous=await db.ShipmentRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.KeyHash==hash,ct);
            if(previous is null)return new("UnknownOutcome");
            if(!previous.KeyBytes.SequenceEqual(key))return new("IdempotencyConflict");
            var found=await db.Shipments.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Id==previous.ShipmentId,ct);
            if(found is null || !found.Actor.SequenceEqual(actor) || !found.FulfillmentId.SequenceEqual(target) || previous.ResultVersion.Length!=8)return new("UnknownOutcome");
            using var original=JsonDocument.Parse(previous.RequestBytes);
            if(!original.RootElement.TryGetProperty("FulfillmentId",out var storedTarget) || storedTarget.GetString()!=fulfillmentId)return new("UnknownOutcome");
            var result=new ShipmentRecoveryResult("Success",View(found,previous.ResultVersion),original.RootElement.Clone());
            await tx.CommitAsync(ct);return result;
        } catch(OperationCanceledException){throw;} catch(ArgumentException){return new("InvalidInput");} catch(Exception){return new("TechnicalFailure");}
    }
    public async Task<ShipmentResult> ExecuteAsync(ShipmentCommand command,bool recovery=false,CancellationToken ct=default)
    {
        if(contexts is null || authorizer is null) return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct); if(context?.Actor is null || context.Company is null) return new("ContextUnavailable");
        if(!await authorizer.CanRecordAsync(context,ct)) return new("Unauthorized");
        if(command is null || string.IsNullOrWhiteSpace(command.Key) || command.Key.Length>200 || string.IsNullOrWhiteSpace(command.ExpectedVersion) || string.IsNullOrWhiteSpace(command.Movement) || command.OccurredAt==default) return new("InvalidInput");
        var committing=false;
        try {
            var fulfillment=new FulfillmentId(command.FulfillmentId); var company=Key(context.Company.Value); var target=Key(fulfillment.Value);
            var key=JsonSerializer.SerializeToUtf8Bytes(new[] { context.Actor.Value,command.Key }); var hash=SHA256.HashData(key);
            var request=JsonSerializer.SerializeToUtf8Bytes(new { command.FulfillmentId,command.ExpectedVersion,command.Movement,command.Carrier,command.Tracking,command.Route,occurredAt=command.OccurredAt.ToUniversalTime().ToString("O") });
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct); var sql=tx.GetDbTransaction();
            var previous=await db.ShipmentRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.KeyHash==hash,ct);
            if(previous is not null) {
                if(!previous.KeyBytes.SequenceEqual(key) || !previous.RequestBytes.SequenceEqual(request)) return new("IdempotencyConflict");
                var found=await db.Shipments.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Id==previous.ShipmentId,ct);
                if(found is null || previous.ResultVersion.Length!=8) return new("UnknownOutcome");
                return new("Success",View(found,previous.ResultVersion),true);
            }
            if(recovery) return new("UnknownOutcome");
            var first=await db.PlanLines.AsNoTracking().Where(x=>x.FulfillmentId==target).OrderBy(x=>x.Position).FirstOrDefaultAsync(ct);
            if(first is null) return new("NotFound");
            var material=await new SqlFulfillmentPlanStore(db).ReadForDepartureAsync(sql,context.Company,fulfillment,new FulfillmentLineId(InternalIdentityKeyV1.Decode(first.Id)),command.ExpectedVersion,null,ct);
            if(material is null) return new("NotFound");
            if(!material.InProgress || !await coverage.IsAuthoritativeAsync(sql,context.Company,fulfillment,ct)) return new("BusinessPrecondition");
            if(await db.Shipments.AsNoTracking().AnyAsync(x=>x.FulfillmentId==target,ct)) return new("BusinessPrecondition");
            await using var inventory=new InventoryDbContext(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(sql.Connection!).Options); await inventory.Database.UseTransactionAsync(sql,ct);
            var departures=await new SqlStockDepartureStore(inventory).ReadFulfillmentHistoryAsync(sql,context.Company,fulfillment.Value,ct);
            await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(sql.Connection!).Options); await sales.Database.UseTransactionAsync(sql,ct);
            var source=await new SqlSalesDraftStore(sales,references).ReadSavedAsync(context.Company,new SalesOrderId(material.Fulfillment.SalesOrderId),ct);
            if(source.Order?.Commitment is null) return new("BusinessPrecondition");
            SqlFulfillmentDeliveryCoordinator.ValidateCommittedProvenance(material.Fulfillment,source.Order.Commitment.Lines,departures);
            var lines=SqlFulfillmentDeliveryCoordinator.MapDepartureFacts(context.Company,material.Fulfillment,departures);
            if(lines.Any(x=>x.Allocated!=x.Departed)) return new("BusinessPrecondition");
            var row=new FulfillmentShipmentRow { Id=Key(Guid.NewGuid().ToString("N")),Company=company,FulfillmentId=target,Warehouse=Key(material.Fulfillment.WarehouseId),Actor=Key(context.Actor.Value),OccurredAt=command.OccurredAt,Movement=command.Movement,Carrier=command.Carrier,Tracking=command.Tracking,Route=command.Route };
            db.Shipments.Add(row);
            var header=await db.Plans.SingleAsync(x=>x.Company==company && x.Id==target,ct); db.Entry(header).Property(x=>x.State).IsModified=true;
            await db.SaveChangesAsync(ct); if(header.Version is not {Length:8}) throw new InvalidOperationException("Fulfillment version unavailable.");
            db.ShipmentRequests.Add(new() { Company=company,KeyHash=hash,KeyBytes=key,RequestBytes=request,ShipmentId=row.Id,ResultVersion=header.Version.ToArray() });
            await db.SaveChangesAsync(ct); var result=View(row,header.Version); committing=true; await tx.CommitAsync(ct); return new("Success",result);
        } catch(StaleFulfillmentVersionException) when(!committing) { return new("StaleConflict"); }
        catch(DbUpdateConcurrencyException) when(!committing) { return new("StaleConflict"); }
        catch(OperationCanceledException) when(!committing) { throw; }
        catch(ArgumentException) when(!committing) { return new("InvalidInput"); }
        catch(Exception) { return new(committing?"UnknownOutcome":"TechnicalFailure"); }
        finally { db.ChangeTracker.Clear(); }
    }
    public async Task<ShipmentResult> ReadAsync(string fulfillmentId,CancellationToken ct=default)
    {
        if(contexts is null || authorizer is null) return new("ContextUnavailable");
        var context=await contexts.GetAsync(ct); if(context?.Actor is null || context.Company is null) return new("ContextUnavailable");
        if(!await authorizer.CanReadAsync(context,ct)) return new("Unauthorized");
        try {
            var company=Key(context.Company.Value); var id=Key(fulfillmentId);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            var header=await db.Plans.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.Id==id,ct); if(header is null) return new("NotFound");
            var row=await db.Shipments.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==company && x.FulfillmentId==id,ct);
            if(header.Version is not {Length:8}) return new("TechnicalFailure");
            var result=new ShipmentResult("Success",row is null?null:View(row,header.Version)); await tx.CommitAsync(ct); return result;
        } catch(OperationCanceledException) { throw; } catch(ArgumentException) { return new("InvalidInput"); } catch(Exception) { return new("TechnicalFailure"); }
    }
}
