using System;
using System.Collections.Generic;
using System.Linq;
using Hamgam.Inventory.Domain;
using Hamgam.Foundation.Contracts;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Inventory.Persistence;

// Inactive owner read representation. No issuance, write path, or concurrency policy is selected.
public sealed class DepartureHistoryRow
{
    public string Company { get; set; } = ""; public string Id { get; set; } = ""; public string Fulfillment { get; set; } = "";
    public string Line { get; set; } = ""; public string Good { get; set; } = ""; public string Warehouse { get; set; } = "";
    public decimal Amount { get; set; } public string Uom { get; set; } = ""; public string Actor { get; set; } = ""; public DateTimeOffset OccurredAt { get; set; }
    public List<DepartureConsumptionRow> Consumption { get; set; } = new();
}
public sealed class DepartureConsumptionRow
{
    public string Company { get; set; } = ""; public string DepartureId { get; set; } = ""; public string Reservation { get; set; } = "";
    public int Position { get; set; } public decimal Amount { get; set; } public string Uom { get; set; } = "";
}
// Current on-hand is independent from immutable departure history. A concurrency version
// is deliberately not invented while its owner contract and storage policy are undecided.
public sealed class OnHandReadRow
{
    public string Company { get; set; } = ""; public string Warehouse { get; set; } = ""; public string Good { get; set; } = "";
    public decimal Amount { get; set; } public string Uom { get; set; } = "";
}
public sealed class G12StockReadContext(DbContextOptions<G12StockReadContext> options) : DbContext(options)
{
    public DbSet<DepartureHistoryRow> Departures => Set<DepartureHistoryRow>();
    public DbSet<OnHandReadRow> OnHand => Set<OnHandReadRow>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("inventory"); b.Entity<DepartureHistoryRow>().ToTable("G12DepartureHistoryRead").HasKey(x=>new { x.Company,x.Id });
        b.Entity<DepartureConsumptionRow>().ToTable("G12DepartureConsumptionRead").HasKey(x=>new { x.Company,x.DepartureId,x.Reservation });
        b.Entity<DepartureHistoryRow>().HasMany(x=>x.Consumption).WithOne().HasForeignKey(x=>new { x.Company,x.DepartureId });
        b.Entity<OnHandReadRow>().ToTable("G12OnHandRead").HasKey(x=>new { x.Company,x.Warehouse,x.Good });
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw new InvalidOperationException("Read-only model.");
    public override System.Threading.Tasks.Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,System.Threading.CancellationToken ct=default) => throw new InvalidOperationException("Read-only model.");
}
public static class DepartureHistoryMapper
{
    public static Quantity RestoreOnHand(OnHandReadRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        _ = new CompanyId(row.Company); InternalIdentityKeyV1.Validate(row.Warehouse); InternalIdentityKeyV1.Validate(row.Good);
        if(row.Amount < 0) throw new ArgumentException("On-hand cannot be negative.",nameof(row));
        return new Quantity(row.Amount,new UomId(row.Uom));
    }
    public static StockDeparture Restore(DepartureHistoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if(row.Consumption is null || row.Consumption.Any(x=>x is null || x.Company!=row.Company || x.DepartureId!=row.Id)) throw new ArgumentException("Invalid consumption ownership.");
        var consumption=row.Consumption.OrderBy(x=>x.Position).ToArray();
        if(consumption.Where((x,i)=>x.Position!=i).Any()) throw new ArgumentException("Invalid consumption order.");
        return new(new(row.Id),new(row.Company),row.Fulfillment,row.Line,row.Good,row.Warehouse,new(row.Amount,new(row.Uom)),new(row.Actor),row.OccurredAt,
            consumption.Select(x=>new ReservationConsumption(x.Reservation,new(x.Amount,new(x.Uom)))));
    }
}
