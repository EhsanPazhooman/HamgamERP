using System;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Application.Fulfillment;
using Hamgam.Foundation.Contracts;
using Hamgam.Fulfillment.Domain;
using Hamgam.Inventory.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Application.Inventory;

// Only creation of a new, isolated Fulfillment can establish coverage. Legacy
// Fulfillments remain unverified; no reservation fact is synthesized.
public sealed class SqlInventoryReservationCoverage : IFulfillmentInventoryReservationAuthority
{
    private const string LastCoveredMigration="20261120202319_AddReservationRequestOutcomes";
    // These migrations add display metadata or command-key evidence without changing reservation provenance.
    private static readonly string[] NonMaterialMigrations =
        ["20261124135610_AddWarehouseDisplayName", "20261217104721_CloseUnusedStockDepartureKeys"];
    private static async Task<bool> SchemaIsCoveredAsync(InventoryDbContext db,CancellationToken ct)
    {
        var applied=(await db.Database.GetAppliedMigrationsAsync(ct))
            .Where(x=>!NonMaterialMigrations.Contains(x,StringComparer.Ordinal)).Order(StringComparer.Ordinal).ToArray();
        var expected=db.Database.GetMigrations().Where(x=>StringComparer.Ordinal.Compare(x,LastCoveredMigration)<=0).Order(StringComparer.Ordinal).ToArray();
        return applied.Contains(LastCoveredMigration,StringComparer.Ordinal) && applied.SequenceEqual(expected,StringComparer.Ordinal);
    }
    private static InventoryDbContext Open(DbTransaction tx)
    {
        if(tx.Connection is not SqlConnection connection || connection.State!=ConnectionState.Open || tx.IsolationLevel!=IsolationLevel.Serializable)
            throw new InvalidOperationException("A shared serializable SQL transaction is required.");
        return new(new DbContextOptionsBuilder<InventoryDbContext>().UseSqlServer(connection,sql=>sql.MigrationsHistoryTable("__EFMigrationsHistory","inventory")).Options);
    }
    public async Task EstablishAsync(DbTransaction tx,CompanyId company,FulfillmentId fulfillment,CancellationToken ct)
    {
        await using var db=Open(tx); await db.Database.UseTransactionAsync(tx,ct);
        if(!await SchemaIsCoveredAsync(db,ct)) throw new InvalidOperationException("Inventory schema coverage is unavailable.");
        var owner=InternalIdentityKeyV1.Encode(company.Value); var id=InternalIdentityKeyV1.Encode(fulfillment.Value);
        if(await db.Reservations.AsNoTracking().AnyAsync(x=>x.Fulfillment==id,ct) || await db.Departures.AsNoTracking().AnyAsync(x=>x.Fulfillment==id,ct) || await db.FulfillmentCoverage.AsNoTracking().AnyAsync(x=>x.Fulfillment==id,ct))
            throw new InvalidOperationException("Fulfillment Inventory history cannot be certified.");
        db.FulfillmentCoverage.Add(new InventoryFulfillmentCoverageRow { Company=owner,Fulfillment=id });
        await db.SaveChangesAsync(ct);
    }
    public async Task<bool> IsAuthoritativeAsync(DbTransaction tx,CompanyId company,FulfillmentId fulfillment,CancellationToken ct)
    {
        await using var db=Open(tx); await db.Database.UseTransactionAsync(tx,ct);
        if(!await SchemaIsCoveredAsync(db,ct)) return false;
        var owner=InternalIdentityKeyV1.Encode(company.Value); var id=InternalIdentityKeyV1.Encode(fulfillment.Value);
        return await db.FulfillmentCoverage.AsNoTracking().AnyAsync(x=>x.Company==owner && x.Fulfillment==id,ct);
    }
}
