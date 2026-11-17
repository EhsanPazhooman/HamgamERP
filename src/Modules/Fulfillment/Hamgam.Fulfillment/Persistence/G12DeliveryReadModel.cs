using System;
using System.Collections.Generic;
using System.Linq;
using Hamgam.Fulfillment.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Fulfillment.Persistence;

public sealed class PlanReadRow
{
    public string Company { get; set; } = ""; public string Id { get; set; } = ""; public string Number { get; set; } = ""; public string Version { get; set; } = "";
    public string SalesOrderId { get; set; } = ""; public string WarehouseId { get; set; } = "";
    public string? CancelActor { get; set; } public DateTimeOffset? CancelAt { get; set; } public string? CancelReason { get; set; }
    public List<PlanLineRow> Lines { get; set; } = new(); public List<PlanWarehouseHistoryRow> Warehouses { get; set; } = new();
}
public sealed class PlanLineRow
{
    public string Company { get; set; } = ""; public string PlanId { get; set; } = ""; public string Id { get; set; } = ""; public int Position { get; set; }
    public string SalesLineId { get; set; } = ""; public decimal Amount { get; set; } public string Uom { get; set; } = "";
}
public sealed class PlanWarehouseHistoryRow
{
    public string Company { get; set; } = ""; public string PlanId { get; set; } = ""; public int Position { get; set; }
    public string Previous { get; set; } = ""; public string Current { get; set; } = ""; public string Actor { get; set; } = ""; public DateTimeOffset At { get; set; }
}
// Unregistered read representation; names and physical constraints are not an approved schema.
// The document's material is the immutable linked Delivery, as in the owner Domain model.
public sealed class DeliveryHistoryRow
{
    public string Company { get; set; } = ""; public string DeliveryId { get; set; } = ""; public string FulfillmentId { get; set; } = "";
    public string DocumentId { get; set; } = ""; public string DocumentNumber { get; set; } = ""; public string Receiver { get; set; } = "";
    public string Actor { get; set; } = ""; public DateTimeOffset OccurredAt { get; set; } public byte[] Destination { get; set; } = Array.Empty<byte>();
    public List<DeliveryHistoryLineRow> Lines { get; set; } = new();
}
public sealed class DeliveryHistoryLineRow
{
    public string Company { get; set; } = ""; public string DeliveryId { get; set; } = ""; public int Position { get; set; }
    public string FulfillmentLineId { get; set; } = ""; public string SalesLineId { get; set; } = ""; public decimal Amount { get; set; } public string Uom { get; set; } = "";
}
public sealed class G12DeliveryReadContext(DbContextOptions<G12DeliveryReadContext> options) : DbContext(options)
{
    public DbSet<DeliveryHistoryRow> Deliveries => Set<DeliveryHistoryRow>();
    public DbSet<PlanReadRow> Plans => Set<PlanReadRow>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("fulfillment"); b.Entity<DeliveryHistoryRow>().ToTable("G12DeliveryHistoryRead").HasKey(x=>new { x.Company,x.DeliveryId });
        b.Entity<DeliveryHistoryLineRow>().ToTable("G12DeliveryHistoryLineRead").HasKey(x=>new { x.Company,x.DeliveryId,x.FulfillmentLineId });
        b.Entity<DeliveryHistoryRow>().HasMany(x=>x.Lines).WithOne().HasForeignKey(x=>new { x.Company,x.DeliveryId });
        b.Entity<PlanReadRow>().ToTable("G12PlanRead").HasKey(x=>new { x.Company,x.Id });
        b.Entity<PlanLineRow>().ToTable("G12PlanLineRead").HasKey(x=>new { x.Company,x.PlanId,x.Id });
        b.Entity<PlanWarehouseHistoryRow>().ToTable("G12PlanWarehouseHistoryRead").HasKey(x=>new { x.Company,x.PlanId,x.Position });
        b.Entity<PlanReadRow>().HasMany(x=>x.Lines).WithOne().HasForeignKey(x=>new { x.Company,x.PlanId });
        b.Entity<PlanReadRow>().HasMany(x=>x.Warehouses).WithOne().HasForeignKey(x=>new { x.Company,x.PlanId });
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw new InvalidOperationException("Read-only model.");
    public override System.Threading.Tasks.Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,System.Threading.CancellationToken ct=default) => throw new InvalidOperationException("Read-only model.");
}
public static class DeliveryHistoryMapper
{
    public static (PlannedFulfillment Plan, string Version) RestorePlan(PlanReadRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if(string.IsNullOrWhiteSpace(row.Version) || row.Lines is null || row.Warehouses is null || row.Lines.Any(l=>l is null || l.Company!=row.Company || l.PlanId!=row.Id) || row.Warehouses.Any(h=>h is null || h.Company!=row.Company || h.PlanId!=row.Id)) throw new ArgumentException("Invalid plan ownership or version.");
        var lines=row.Lines.OrderBy(l=>l.Position).ToArray(); var history=row.Warehouses.OrderBy(h=>h.Position).ToArray();
        if(lines.Where((l,i)=>l.Position!=i).Any() || history.Where((h,i)=>h.Position!=i).Any()) throw new ArgumentException("Invalid history order.");
        var anyCancel=row.CancelActor is not null || row.CancelAt is not null || row.CancelReason is not null;
        if(anyCancel && (row.CancelActor is null || row.CancelAt is null || row.CancelReason is null)) throw new ArgumentException("Incomplete cancellation.");
        var cancellation=anyCancel ? new FulfillmentCancellation(new(row.CancelActor!),row.CancelAt!.Value,row.CancelReason!) : null;
        var plan=PlannedFulfillment.Restore(new(row.Id),new(row.Number),new(row.Company),row.SalesOrderId,row.WarehouseId,
            lines.Select(l=>new FulfillmentAllocation(new(l.Id),l.SalesLineId,new(l.Amount,new(l.Uom)))),
            history.Select(h=>new WarehouseChange(h.Previous,h.Current,new(h.Actor),h.At)),cancellation);
        return (plan,row.Version);
    }
    public static (SuccessfulDelivery Delivery, DeliveryDocument Document) Restore(DeliveryHistoryRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if(row.Lines is null || row.Lines.Any(l=>l is null || l.Company!=row.Company || l.DeliveryId!=row.DeliveryId)) throw new ArgumentException("Invalid delivery line ownership.");
        var lines=row.Lines.OrderBy(l=>l.Position).ToArray();
        if(lines.Where((l,i)=>l.Position!=i).Any()) throw new ArgumentException("Invalid delivery line positions.");
        var delivery=new SuccessfulDelivery(new(row.DeliveryId),new(row.Company),new(row.FulfillmentId),row.Receiver,
            new(row.Destination),new(row.Actor),row.OccurredAt,lines.Select(l=>new DeliveryMaterialLine(new(l.FulfillmentLineId),l.SalesLineId,new(l.Amount,new(l.Uom)))));
        return (delivery,new DeliveryDocument(new(row.DocumentId),new(row.DocumentNumber),delivery));
    }
}
