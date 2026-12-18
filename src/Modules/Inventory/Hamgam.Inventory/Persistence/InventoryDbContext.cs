using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Hamgam.Inventory.Persistence;

public sealed class InventoryDbContext(DbContextOptions<InventoryDbContext> options) : DbContext(options)
{
    internal DbSet<InventoryOnHandRow> OnHand => Set<InventoryOnHandRow>();
    internal DbSet<InventoryDepartureRow> Departures => Set<InventoryDepartureRow>();
    internal DbSet<InventoryDepartureRequestRow> DepartureRequests => Set<InventoryDepartureRequestRow>();
    internal DbSet<ClosedStockDepartureKeyRow> ClosedDepartureKeys => Set<ClosedStockDepartureKeyRow>();
    internal DbSet<InventoryFulfillmentCoverageRow> FulfillmentCoverage => Set<InventoryFulfillmentCoverageRow>();
    internal DbSet<InventoryConsumptionRow> Consumptions => Set<InventoryConsumptionRow>();
    internal DbSet<InventoryReservationRow> Reservations => Set<InventoryReservationRow>();
    internal DbSet<InventoryReservationFactRow> ReservationFacts => Set<InventoryReservationFactRow>();
    internal DbSet<InventoryReservationRequestRow> ReservationRequests => Set<InventoryReservationRequestRow>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("inventory");
        var row = modelBuilder.Entity<WarehouseRow>();
        row.Property(x => x.DisplayName).HasMaxLength(200);
        row.ToTable("Warehouses");
        row.HasKey(x => x.Id);
        row.Property(x => x.Id).HasField("_id").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).ValueGeneratedNever();
        row.Property(x => x.CompanyKey).HasField("_companyKey").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).IsRequired();
        var comparer = new ValueComparer<byte[]>((a, b) => a != null && b != null && a.SequenceEqual(b), a => a.Aggregate(17, (h, b) => unchecked(h * 31 + b)), a => (byte[])a.Clone());
        row.Metadata.FindProperty(nameof(WarehouseRow.Id))!.SetValueComparer(comparer);
        row.Metadata.FindProperty(nameof(WarehouseRow.CompanyKey))!.SetValueComparer(comparer);
        var stock=modelBuilder.Entity<InventoryOnHandRow>(); stock.ToTable("OnHand"); stock.HasKey(x=>new { x.Company,x.Warehouse,x.Good });
        stock.Property(x=>x.Company).HasColumnType("varbinary(258)"); stock.Property(x=>x.Warehouse).HasColumnType("varbinary(258)"); stock.Property(x=>x.Good).HasColumnType("varbinary(258)");
        stock.Property(x=>x.Uom).HasColumnType("varbinary(258)").IsRequired(); stock.Property(x=>x.AmountBits).HasColumnType("binary(16)").IsRequired(); stock.Property(x=>x.Version).IsRowVersion();
        var departure=modelBuilder.Entity<InventoryDepartureRow>(); departure.ToTable("StockDepartures"); departure.HasKey(x=>x.Id);
        departure.Property(x=>x.Id).HasColumnType("varbinary(258)").ValueGeneratedNever(); departure.Property(x=>x.Company).HasColumnType("varbinary(258)").IsRequired();
        departure.Property(x=>x.Fulfillment).HasColumnType("varbinary(258)").IsRequired(); departure.Property(x=>x.Line).HasColumnType("varbinary(258)").IsRequired();
        departure.Property(x=>x.Good).HasColumnType("varbinary(258)").IsRequired(); departure.Property(x=>x.Warehouse).HasColumnType("varbinary(258)").IsRequired();
        departure.Property(x=>x.Uom).HasColumnType("varbinary(258)").IsRequired(); departure.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired(); departure.Property(x=>x.AmountBits).HasColumnType("binary(16)").IsRequired();
        departure.HasIndex(x=>new { x.Company,x.Fulfillment,x.Line });
        var request=modelBuilder.Entity<InventoryDepartureRequestRow>(); request.ToTable("StockDepartureRequests");
        request.HasKey(x=>new { x.Company,x.KeyHash }); request.Property(x=>x.Company).HasColumnType("varbinary(258)"); request.Property(x=>x.KeyHash).HasColumnType("binary(32)");
        request.Property(x=>x.KeyBytes).IsRequired(); request.Property(x=>x.RequestBytes).IsRequired(); request.Property(x=>x.DepartureId).HasColumnType("varbinary(258)").IsRequired();
        request.Property(x=>x.ResultVersion).HasColumnType("binary(8)").IsRequired(); request.HasOne<InventoryDepartureRow>().WithMany().HasForeignKey(x=>x.DepartureId).OnDelete(DeleteBehavior.Restrict);
        var closed = modelBuilder.Entity<ClosedStockDepartureKeyRow>();
        closed.ToTable("ClosedStockDepartureKeys");
        closed.HasKey(x => new { x.Company, x.KeyHash });
        closed.Property(x => x.Company).HasColumnType("varbinary(258)");
        closed.Property(x => x.KeyHash).HasColumnType("binary(32)");
        closed.Property(x => x.Fulfillment).HasColumnType("varbinary(258)");
        var coverage=modelBuilder.Entity<InventoryFulfillmentCoverageRow>(); coverage.ToTable("FulfillmentReservationCoverage");
        coverage.HasKey(x=>new { x.Company,x.Fulfillment }); coverage.Property(x=>x.Company).HasColumnType("varbinary(258)"); coverage.Property(x=>x.Fulfillment).HasColumnType("varbinary(258)");
        var consumption=modelBuilder.Entity<InventoryConsumptionRow>(); consumption.ToTable("DepartureConsumptions"); consumption.HasKey(x=>new { x.DepartureId,x.Position });
        consumption.Property(x=>x.DepartureId).HasColumnType("varbinary(258)"); consumption.Property(x=>x.Reservation).HasColumnType("varbinary(258)").IsRequired();
        consumption.Property(x=>x.Uom).HasColumnType("varbinary(258)").IsRequired(); consumption.Property(x=>x.AmountBits).HasColumnType("binary(16)").IsRequired();
        consumption.HasIndex(x=>new { x.DepartureId,x.Reservation }).IsUnique();
        consumption.HasOne<InventoryDepartureRow>().WithMany().HasForeignKey(x=>x.DepartureId).OnDelete(DeleteBehavior.Restrict);
        var reservation=modelBuilder.Entity<InventoryReservationRow>(); reservation.ToTable("Reservations"); reservation.HasKey(x=>x.Id);
        reservation.Property(x=>x.Id).HasColumnType("varbinary(258)").ValueGeneratedNever(); reservation.Property(x=>x.Company).HasColumnType("varbinary(258)").IsRequired();
        reservation.Property(x=>x.Fulfillment).HasColumnType("varbinary(258)").IsRequired(); reservation.Property(x=>x.Line).HasColumnType("varbinary(258)").IsRequired();
        reservation.Property(x=>x.Warehouse).HasColumnType("varbinary(258)").IsRequired(); reservation.Property(x=>x.Good).HasColumnType("varbinary(258)").IsRequired(); reservation.Property(x=>x.Uom).HasColumnType("varbinary(258)").IsRequired();
        reservation.Property(x=>x.CreatedBy).HasColumnType("varbinary(258)").IsRequired();
        reservation.Property(x=>x.OriginalBits).HasColumnType("binary(16)").IsRequired(); reservation.Property(x=>x.Version).IsRowVersion();
        reservation.HasIndex(x=>new { x.Company,x.Fulfillment,x.Line }); reservation.HasIndex(x=>new { x.Company,x.Warehouse,x.Good });
        var rf=modelBuilder.Entity<InventoryReservationFactRow>(); rf.ToTable("ReservationFacts",t=>t.HasCheckConstraint("CK_ReservationFacts_Kind", "([Kind] = 1 AND [DepartureId] IS NOT NULL) OR ([Kind] = 2 AND [DepartureId] IS NULL)"));
        rf.HasKey(x=>new { x.ReservationId,x.Sequence }); rf.Property(x=>x.ReservationId).HasColumnType("varbinary(258)"); rf.Property(x=>x.DepartureId).HasColumnType("varbinary(258)");
        rf.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired(); rf.Property(x=>x.AmountBits).HasColumnType("binary(16)").IsRequired();
        rf.HasIndex(x=>new { x.ReservationId,x.DepartureId }).IsUnique().HasFilter("[DepartureId] IS NOT NULL");
        rf.HasOne<InventoryReservationRow>().WithMany().HasForeignKey(x=>x.ReservationId).OnDelete(DeleteBehavior.Restrict);
        rf.HasOne<InventoryDepartureRow>().WithMany().HasForeignKey(x=>x.DepartureId).OnDelete(DeleteBehavior.Restrict);
        var rr=modelBuilder.Entity<InventoryReservationRequestRow>(); rr.ToTable("ReservationRequests");
        rr.HasKey(x=>new { x.Company,x.KeyHash }); rr.Property(x=>x.Company).HasColumnType("varbinary(258)"); rr.Property(x=>x.KeyHash).HasColumnType("binary(32)");
        rr.Property(x=>x.KeyBytes).IsRequired(); rr.Property(x=>x.RequestBytes).IsRequired(); rr.Property(x=>x.ResultJson).IsRequired();
    }
    private void ValidateChanges()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries<WarehouseRow>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Warehouse identity and ownership cannot be changed through this candidate context.");
        if(ChangeTracker.Entries<InventoryDepartureRow>().Any(x=>x.State is EntityState.Modified or EntityState.Deleted) || ChangeTracker.Entries<InventoryConsumptionRow>().Any(x=>x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Stock departure history is immutable.");
        if(ChangeTracker.Entries<InventoryDepartureRequestRow>().Any(x=>x.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Stock departure outcomes are immutable.");
        if (ChangeTracker.Entries<ClosedStockDepartureKeyRow>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Closed stock departure keys are immutable.");
        if(ChangeTracker.Entries<InventoryFulfillmentCoverageRow>().Any(x=>x.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Inventory coverage markers are immutable.");
        if(ChangeTracker.Entries<InventoryOnHandRow>().Any(x=>x.State==EntityState.Deleted || (x.State==EntityState.Modified && x.Property(y=>y.Uom).IsModified)))
            throw new InvalidOperationException("On-hand identity and unit are immutable.");
        if(ChangeTracker.Entries<InventoryReservationRow>().Any(x=>x.State==EntityState.Deleted || (x.State==EntityState.Modified && (x.Property(y=>y.Company).IsModified || x.Property(y=>y.Fulfillment).IsModified || x.Property(y=>y.Line).IsModified || x.Property(y=>y.Warehouse).IsModified || x.Property(y=>y.Good).IsModified || x.Property(y=>y.Uom).IsModified || x.Property(y=>y.OriginalBits).IsModified || x.Property(y=>y.CreatedBy).IsModified || x.Property(y=>y.CreatedAt).IsModified))))
            throw new InvalidOperationException("Reservation identity and original facts are immutable.");
        if(ChangeTracker.Entries<InventoryReservationFactRow>().Any(x=>x.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Reservation history is immutable.");
        if(ChangeTracker.Entries<InventoryReservationRequestRow>().Any(x=>x.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Reservation outcomes are immutable.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { ValidateChanges(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default) { ValidateChanges(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct); }
}
internal sealed class InventoryOnHandRow { public byte[] Company {get;set;}=[]; public byte[] Warehouse {get;set;}=[]; public byte[] Good {get;set;}=[]; public byte[] Uom {get;set;}=[]; public byte[] AmountBits {get;set;}=[]; public byte[] Version {get;set;}=[]; }
internal sealed class InventoryDepartureRow { public byte[] Id {get;set;}=[]; public byte[] Company {get;set;}=[]; public byte[] Fulfillment {get;set;}=[]; public byte[] Line {get;set;}=[]; public byte[] Good {get;set;}=[]; public byte[] Warehouse {get;set;}=[]; public byte[] AmountBits {get;set;}=[]; public byte[] Uom {get;set;}=[]; public byte[] Actor {get;set;}=[]; public DateTimeOffset OccurredAt {get;set;} }
internal sealed class InventoryDepartureRequestRow { public byte[] Company {get;set;}=[]; public byte[] KeyHash {get;set;}=[]; public byte[] KeyBytes {get;set;}=[]; public byte[] RequestBytes {get;set;}=[]; public byte[] DepartureId {get;set;}=[]; public byte[] ResultVersion {get;set;}=[]; }
internal sealed class InventoryFulfillmentCoverageRow { public byte[] Company {get;set;}=[]; public byte[] Fulfillment {get;set;}=[]; }
internal sealed class InventoryConsumptionRow { public byte[] DepartureId {get;set;}=[]; public int Position {get;set;} public byte[] Reservation {get;set;}=[]; public byte[] AmountBits {get;set;}=[]; public byte[] Uom {get;set;}=[]; }
internal sealed class InventoryReservationRow { public byte[] Id {get;set;}=[]; public byte[] Company {get;set;}=[]; public byte[] Fulfillment {get;set;}=[]; public byte[] Line {get;set;}=[]; public byte[] Warehouse {get;set;}=[]; public byte[] Good {get;set;}=[]; public byte[] Uom {get;set;}=[]; public byte[] OriginalBits {get;set;}=[]; public byte[] CreatedBy {get;set;}=[]; public DateTimeOffset CreatedAt {get;set;} public int Revision {get;set;} public byte[] Version {get;set;}=[]; }
internal sealed class InventoryReservationFactRow { public byte[] ReservationId {get;set;}=[]; public int Sequence {get;set;} public int Kind {get;set;} public byte[]? DepartureId {get;set;} public byte[] AmountBits {get;set;}=[]; public byte[] Actor {get;set;}=[]; public DateTimeOffset At {get;set;} }
internal sealed class InventoryReservationRequestRow { public byte[] Company {get;set;}=[]; public byte[] KeyHash {get;set;}=[]; public byte[] KeyBytes {get;set;}=[]; public byte[] RequestBytes {get;set;}=[]; public string ResultJson {get;set;}=""; }
