using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Domain;
using Hamgam.Inventory.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Inventory;

// The Inventory store saves this outcome in the same transaction as stock and
// departure. A missing row never authorizes re-execution during recovery.
public sealed class SqlStockDepartureReplay(InventoryDbContext db)
{
    private static (byte[] Key,byte[] Request) Canonical(ActorId actor,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,string key,string warehouse,Quantity quantity,DateTimeOffset occurrence,IReadOnlyList<ReservationConsumption> mapping)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        return (JsonSerializer.SerializeToUtf8Bytes(new[] { actor.Value,key }),JsonSerializer.SerializeToUtf8Bytes(new {
            fulfillment=fulfillment.Value,line=line.Value,version=version.OpaqueValue,warehouse,amount=quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=quantity.Uom.Value,
            occurrence=occurrence.ToUniversalTime().ToString("O",CultureInfo.InvariantCulture),mapping=mapping.Select(x=>new { id=x.ReservationId,amount=x.Quantity.Amount.ToString("G29",CultureInfo.InvariantCulture),uom=x.Quantity.Uom.Value }).ToArray() }));
    }
    private void Enlisted(DbTransaction transaction)
    {
        if(db.Database.CurrentTransaction?.GetDbTransaction()!=transaction || transaction.Connection!=db.Database.GetDbConnection() || transaction.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("The active serializable Inventory transaction is required.");
    }
    public async Task<DepartureResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,string key,string warehouse,Quantity quantity,DateTimeOffset occurrence,IReadOnlyList<ReservationConsumption> mapping,CancellationToken ct)
    {
        Enlisted(tx); var canonical=Canonical(actor,fulfillment,line,version,key,warehouse,quantity,occurrence,mapping);
        var owner=InternalIdentityKeyV1.Encode(company.Value); var hash=SHA256.HashData(canonical.Key);
        var row=await db.DepartureRequests.AsNoTracking().SingleOrDefaultAsync(x=>x.Company==owner && x.KeyHash==hash,ct);
        if(row is null) return null;
        if(!row.KeyBytes.SequenceEqual(canonical.Key) || !row.RequestBytes.SequenceEqual(canonical.Request)) return new(DepartureCode.IdempotencyConflict);
        if(row.ResultVersion is not {Length:8}) return new(DepartureCode.UnknownOutcome);
        var departure=await new SqlStockDepartureStore(db).ReadInsideAsync(company,new StockDepartureId(InternalIdentityKeyV1.Decode(row.DepartureId)),ct);
        if(departure is null || departure.Actor!=actor || departure.FulfillmentId!=fulfillment.Value || departure.LineId!=line.Value || departure.WarehouseId!=warehouse || departure.Quantity!=quantity || departure.OccurredAt!=occurrence || !departure.Consumption.SequenceEqual(mapping)) return new(DepartureCode.UnknownOutcome);
        return new(DepartureCode.Success,departure,new(Convert.ToBase64String(row.ResultVersion)),InProgress:true,Replayed:true);
    }
    public Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId fulfillment,FulfillmentLineId line,FulfillmentVersion version,string key,string warehouse,Quantity quantity,DateTimeOffset occurrence,IReadOnlyList<ReservationConsumption> mapping,StockDeparture departure,FulfillmentVersion resultVersion,CancellationToken ct)
    {
        Enlisted(tx); ct.ThrowIfCancellationRequested(); var canonical=Canonical(actor,fulfillment,line,version,key,warehouse,quantity,occurrence,mapping);
        if(departure.Company!=company || departure.Actor!=actor || departure.FulfillmentId!=fulfillment.Value || departure.LineId!=line.Value || departure.WarehouseId!=warehouse || departure.Quantity!=quantity || departure.OccurredAt!=occurrence || !departure.Consumption.SequenceEqual(mapping)) throw new InvalidOperationException("Inconsistent departure outcome.");
        var result=Convert.FromBase64String(resultVersion.OpaqueValue); if(result.Length!=8) throw new InvalidOperationException("Invalid result version.");
        db.DepartureRequests.Add(new InventoryDepartureRequestRow { Company=InternalIdentityKeyV1.Encode(company.Value),KeyHash=SHA256.HashData(canonical.Key),KeyBytes=canonical.Key,RequestBytes=canonical.Request,DepartureId=InternalIdentityKeyV1.Encode(departure.Id.Value),ResultVersion=result });
        return Task.CompletedTask;
    }
}
