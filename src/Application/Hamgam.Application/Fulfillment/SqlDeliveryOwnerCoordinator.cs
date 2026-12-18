using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Fulfillment;

public sealed class SqlDeliveryOwnerCoordinator(FulfillmentDbContext db,IFulfillmentInventoryReservationAuthority coverage,ISalesTerminationCoverageReader salesCoverage,ISalesDraftReferenceValidator references) : IFulfillmentDeliveryCoordinator
{
    internal static byte[] KeyBytes(ActorId actor, string key) => JsonSerializer.SerializeToUtf8Bytes(new[] { actor.Value, key });
    internal static Task<bool> LockKeyAsync(DbTransaction tx, CompanyId company, byte[] key, CancellationToken ct) =>
        SqlFulfillmentPlanStore.AcquireCommandKeyAsync(tx, "SuccessfulDelivery", company, key, ct);

    private static (byte[] Key,byte[] Request) Canonical(ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string receiver,DateTimeOffset occurrence)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key); ArgumentException.ThrowIfNullOrWhiteSpace(receiver);
        return (KeyBytes(actor,key),JsonSerializer.SerializeToUtf8Bytes(new { fulfillment=id.Value,version=version.OpaqueValue,receiver,occurrence=occurrence.ToUniversalTime().ToString("O",System.Globalization.CultureInfo.InvariantCulture) }));
    }
    private void Enlisted(DbTransaction tx)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=tx || tx.Connection!=db.Database.GetDbConnection() || tx.IsolationLevel!=IsolationLevel.Serializable) throw new InvalidOperationException("The active serializable Fulfillment transaction is required.");
    }
    public async Task<DeliveryResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string receiver,DateTimeOffset occurrence,CancellationToken ct)
    {
        Enlisted(tx); var canonical=Canonical(actor,id,version,key,receiver,occurrence); var owner=InternalIdentityKeyV1.Encode(company.Value); var hash=SHA256.HashData(canonical.Key);
        if (!await LockKeyAsync(tx, company, canonical.Key, ct)) return new(DeliveryCode.InProgress);
        var row=await db.DeliveryRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct);
        if(row is null) return await ReadClosedAsync(owner,hash,canonical.Key,id,ct);
        return await ReplayAsync(tx,company,actor,id,receiver,occurrence,row,canonical.Key,canonical.Request,ct);
    }

    internal async Task<DeliveryResult?> ReadClosedAsync(byte[] company, byte[] hash, byte[] key, FulfillmentId id, CancellationToken ct)
    {
        var row = await db.ClosedDeliveryKeys.AsNoTracking().SingleOrDefaultAsync(x => x.Company == company && x.KeyHash == hash, ct);
        if (row is null) return null;
        return new(row.KeyBytes.SequenceEqual(key) && row.FulfillmentId.SequenceEqual(InternalIdentityKeyV1.Encode(id.Value))
            ? DeliveryCode.NotApplied : DeliveryCode.IdempotencyConflict);
    }

    internal Task<DeliveryResult> ReplayAsync(DbTransaction tx, CompanyId company, ActorId actor, FulfillmentId id, FulfillmentVersion version,
        string key, string receiver, DateTimeOffset occurrence, FulfillmentDeliveryRequestRow row, CancellationToken ct)
    {
        var canonical = Canonical(actor,id,version,key,receiver,occurrence);
        return ReplayAsync(tx,company,actor,id,receiver,occurrence,row,canonical.Key,canonical.Request,ct);
    }

    private async Task<DeliveryResult> ReplayAsync(DbTransaction tx, CompanyId company, ActorId actor, FulfillmentId id, string receiver,
        DateTimeOffset occurrence, FulfillmentDeliveryRequestRow row, byte[] key, byte[] request, CancellationToken ct)
    {
        if(!row.KeyBytes.SequenceEqual(key) || !row.RequestBytes.SequenceEqual(request)) return new(DeliveryCode.IdempotencyConflict);
        if(row.ResultVersion is not {Length:8}) return new(DeliveryCode.UnknownOutcome);
        var material=await new SqlFulfillmentPlanStore(db).ReadDeliveryInTransactionAsync(tx,company,new DeliveryId(InternalIdentityKeyV1.Decode(row.DeliveryId)),ct);
        if(material is null || material.Delivery.Fulfillment!=id || material.Delivery.Actor!=actor || material.Delivery.Receiver!=receiver || material.Delivery.Occurrence!=occurrence) return new(DeliveryCode.UnknownOutcome);
        return new(DeliveryCode.Success,material.Delivery,material.Document,new(Convert.ToBase64String(row.ResultVersion)),Completed:true,Replayed:true);
    }
    public async Task<FulfillmentDeliveryOwnerMaterial?> LoadAsync(DbTransaction tx,CompanyId company,ActorId actor,PlannedFulfillment plan,CancellationToken ct)
    {
        Enlisted(tx);
        if(plan.Company!=company || tx.Connection is null || !await coverage.IsAuthoritativeAsync(tx,company,plan.Id,ct)) return null;
        await using var sales=new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().UseSqlServer(tx.Connection).Options);
        await sales.Database.UseTransactionAsync(tx,ct);
        var source=await new SqlSalesDraftStore(sales,references).ReadSavedAsync(company,new SalesOrderId(plan.SalesOrderId),ct);
        if(source.Order?.Commitment is null || source.Order.Finalization is not null || await salesCoverage.ReadAsync(tx,source.Order,ct) is null) return null;
        // Reconcile this Fulfillment against all other open allocations and actual
        // deliveries while the shared Sales source lock is held by DeliverAsync.
        var planning=new SqlFulfillmentPlanningCoordinator(new SqlFulfillmentPlanStore(db),references,salesCoverage);
        var capacity=await planning.ForMaintenanceAsync(tx,company,actor,plan,ct);
        if(capacity is null) return null;
        try { _=PlannedFulfillment.Create(plan.Id,plan.BusinessNumber,company,plan.SalesOrderId,plan.WarehouseId,plan.Lines,capacity.CapacityExcludingCurrent); }
        catch(ArgumentException) { return null; }
        catch(InvalidOperationException) { return null; }
        // The calling store has already locked the In Progress header and checked
        // the absence of a Delivery. The wrapper supplies actual departure lines.
        return new(new DeliveryOwnerFacts(company,plan.Id,true,false,Array.Empty<DeliverySourceLine>(),new DeliveryId(Guid.NewGuid().ToString("N")),new DeliveryDocumentId(Guid.NewGuid().ToString("N")),null));
    }
    public Task<bool> ValidateAsync(DbTransaction tx,CompanyId company,PlannedFulfillment plan,SuccessfulDelivery delivery,CancellationToken ct)
    {
        Enlisted(tx); ct.ThrowIfCancellationRequested();
        return Task.FromResult(plan.Company==company && delivery.Company==company && delivery.Fulfillment==plan.Id && delivery.Lines.Count==plan.Lines.Count &&
            plan.Lines.All(x=>delivery.Lines.Any(y=>y.LineId==x.Id && y.SalesOrderLineId==x.SalesOrderLineId && y.Quantity==x.Quantity)));
    }
    public Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string receiver,DateTimeOffset occurrence,SqlDeliveryMaterial material,FulfillmentVersion resultVersion,CancellationToken ct)
    {
        Enlisted(tx); ct.ThrowIfCancellationRequested(); var canonical=Canonical(actor,id,version,key,receiver,occurrence);
        if(material.Delivery.Company!=company || material.Delivery.Fulfillment!=id || material.Delivery.Actor!=actor || material.Delivery.Receiver!=receiver || material.Delivery.Occurrence!=occurrence) throw new InvalidOperationException("Invalid delivery outcome.");
        var result=Convert.FromBase64String(resultVersion.OpaqueValue); if(result.Length!=8) throw new InvalidOperationException("Invalid delivery result version.");
        db.DeliveryRequests.Add(new FulfillmentDeliveryRequestRow { Company=InternalIdentityKeyV1.Encode(company.Value),KeyHash=SHA256.HashData(canonical.Key),KeyBytes=canonical.Key,RequestBytes=canonical.Request,DeliveryId=InternalIdentityKeyV1.Encode(material.Delivery.Id.Value),ResultVersion=result });
        return Task.CompletedTask;
    }
}
