using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Hamgam.Application.Fulfillment;

// A deployment must establish that the Inventory reservation source is complete
// for this Company and transaction; an empty newly-created table is not evidence.
public interface IFulfillmentInventoryReservationAuthority
{
    Task<bool> IsAuthoritativeAsync(DbTransaction tx,CompanyId company,FulfillmentId fulfillment,CancellationToken ct);
}
public interface IFulfillmentCancellationReplay
{
    Task<CancelFulfillmentResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string reason,CancellationToken ct);
    Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string reason,PlannedFulfillment outcome,FulfillmentVersion resultVersion,CancellationToken ct);
}
// Replay is deliberately delegated to an approved binding. Inventory owns the
// release writes; the Fulfillment transaction remains the only committer.
public sealed class SqlFulfillmentCancellationCoordinator(IFulfillmentCancellationReplay replay,IFulfillmentInventoryReservationAuthority authority,TimeProvider clock) : IFulfillmentCancellationCoordinator
{
    public Task<CancelFulfillmentResult?> BeginAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string reason,CancellationToken ct)
        => replay.BeginAsync(tx,company,actor,id,version,key,reason,ct);

    public async Task<CancellationInventoryEvidence?> ReleaseReservationsAsync(DbTransaction tx,CompanyId company,ActorId actor,PlannedFulfillment fulfillment,CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(tx); ArgumentNullException.ThrowIfNull(fulfillment);
        if(fulfillment.Company!=company || tx.Connection is not SqlConnection connection || connection.State!=ConnectionState.Open || tx.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("A same-company open serializable SQL transaction is required.");
        if(!await authority.IsAuthoritativeAsync(tx,company,fulfillment.Id,ct)) throw new InvalidOperationException("Inventory reservation authority is unavailable.");
        var options=new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(connection).Options;
        await using var inventory=new InventoryDbContext(options);
        await inventory.Database.UseTransactionAsync(tx,ct);
        if(!ReferenceEquals(inventory.Database.GetDbConnection(),connection) || !ReferenceEquals(inventory.Database.CurrentTransaction?.GetDbTransaction(),tx))
            throw new InvalidOperationException("Inventory failed to enlist in the Fulfillment transaction.");
        var store=new SqlStockDepartureStore(inventory);
        if((await store.ReadFulfillmentHistoryAsync(tx,company,fulfillment.Id.Value,ct)).Count!=0) throw new InvalidOperationException("Fulfillment has physical departure history.");
        var releases=await store.ReleaseForCancellationAsync(tx,company,fulfillment.Id.Value,actor,clock.GetUtcNow(),ct);
        var evidence=releases.Select(x=>new CancellationReservation(x.Id,x.Quantity)).ToArray();
        return new(Array.AsReadOnly(evidence),Array.AsReadOnly(evidence));
    }

    public Task CompleteAsync(DbTransaction tx,CompanyId company,ActorId actor,FulfillmentId id,FulfillmentVersion version,string key,string reason,PlannedFulfillment outcome,FulfillmentVersion resultVersion,CancellationToken ct)
        => replay.CompleteAsync(tx,company,actor,id,version,key,reason,outcome,resultVersion,ct);
}
