using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Hamgam.Fulfillment.Persistence;

public sealed class FulfillmentDbContext(DbContextOptions<FulfillmentDbContext> options) : DbContext(options)
{
    internal DbSet<FulfillmentPlanRow> Plans => Set<FulfillmentPlanRow>();
    internal DbSet<FulfillmentCreateRequestRow> CreateRequests => Set<FulfillmentCreateRequestRow>();
    internal DbSet<ClosedFulfillmentCreateKeyRow> ClosedCreateKeys => Set<ClosedFulfillmentCreateKeyRow>();
    internal DbSet<FulfillmentPlanLineRow> PlanLines => Set<FulfillmentPlanLineRow>();
    internal DbSet<FulfillmentSourceLockRow> SourceLocks => Set<FulfillmentSourceLockRow>();
    internal DbSet<FulfillmentNumberCounterRow> NumberCounters => Set<FulfillmentNumberCounterRow>();
    internal DbSet<DeliveryDocumentNumberCounterRow> DocumentNumberCounters => Set<DeliveryDocumentNumberCounterRow>();
    internal DbSet<FulfillmentWarehouseHistoryRow> WarehouseHistory => Set<FulfillmentWarehouseHistoryRow>();
    internal DbSet<FulfillmentDestinationRequestRow> DestinationRequests => Set<FulfillmentDestinationRequestRow>();
    internal DbSet<FulfillmentDestinationHistoryRow> DestinationHistory => Set<FulfillmentDestinationHistoryRow>();
    internal DbSet<FulfillmentCancellationRow> Cancellations => Set<FulfillmentCancellationRow>();
    internal DbSet<FulfillmentDeliveryRow> Deliveries => Set<FulfillmentDeliveryRow>();
    internal DbSet<FulfillmentDeliveryRequestRow> DeliveryRequests => Set<FulfillmentDeliveryRequestRow>();
    internal DbSet<ClosedDeliveryKeyRow> ClosedDeliveryKeys => Set<ClosedDeliveryKeyRow>();
    internal DbSet<FulfillmentDeliveryLineRow> DeliveryLines => Set<FulfillmentDeliveryLineRow>();
    internal DbSet<FulfillmentShipmentRow> Shipments => Set<FulfillmentShipmentRow>();
    internal DbSet<FulfillmentShipmentRequestRow> ShipmentRequests => Set<FulfillmentShipmentRequestRow>();
    internal DbSet<FulfillmentCancellationRequestRow> CancellationRequests => Set<FulfillmentCancellationRequestRow>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("fulfillment");
        var h=modelBuilder.Entity<FulfillmentPlanRow>();
        h.ToTable("Fulfillments", t=>t.HasCheckConstraint("CK_Fulfillments_State", "[State] IN (0,1,2,3)"));
        h.HasKey(x=>x.Id); h.Property(x=>x.Id).HasColumnType("varbinary(258)").ValueGeneratedNever();
        h.Property(x=>x.Company).HasColumnType("varbinary(258)").IsRequired(); h.Property(x=>x.SalesOrderId).HasColumnType("varbinary(258)").IsRequired();
        h.Property(x=>x.WarehouseId).HasColumnType("varbinary(258)").IsRequired(); h.Property(x=>x.Number).IsRequired();
        h.Property(x=>x.NumberKeyHash).HasColumnType("binary(32)").IsRequired(); h.Property(x=>x.Version).IsRowVersion();
        h.HasIndex(x=>new { x.Company,x.NumberKeyHash }).IsUnique(); h.HasIndex(x=>new { x.Company,x.SalesOrderId });
        var request=modelBuilder.Entity<FulfillmentCreateRequestRow>(); request.ToTable("FulfillmentCreateRequests");
        request.HasKey(x=>new { x.Company,x.KeyHash }); request.Property(x=>x.Company).HasColumnType("varbinary(258)");
        request.Property(x=>x.KeyHash).HasColumnType("binary(32)"); request.Property(x=>x.KeyBytes).IsRequired();
        request.Property(x=>x.RequestBytes).IsRequired(); request.Property(x=>x.Outcome).IsRequired();
        request.Property(x=>x.ResultVersion).HasColumnType("binary(8)").IsRequired();
        request.Property(x=>x.FulfillmentId).HasColumnType("varbinary(258)").IsRequired();
        request.HasOne<FulfillmentPlanRow>().WithMany().HasForeignKey(x=>x.FulfillmentId).OnDelete(DeleteBehavior.Restrict);
        var closed = modelBuilder.Entity<ClosedFulfillmentCreateKeyRow>();
        closed.ToTable("ClosedFulfillmentCreateKeys");
        closed.HasKey(x => new { x.Company, x.KeyHash });
        closed.Property(x => x.Company).HasColumnType("varbinary(258)");
        closed.Property(x => x.KeyHash).HasColumnType("binary(32)");
        closed.Property(x => x.KeyBytes).IsRequired();
        closed.Property(x => x.SalesOrderId).HasColumnType("varbinary(258)").IsRequired();
        var l=modelBuilder.Entity<FulfillmentPlanLineRow>(); l.ToTable("FulfillmentLines"); l.HasKey(x=>new { x.FulfillmentId,x.Id });
        l.Property(x=>x.FulfillmentId).HasColumnType("varbinary(258)"); l.Property(x=>x.Id).HasColumnType("varbinary(258)");
        l.Property(x=>x.SalesLineId).HasColumnType("varbinary(258)").IsRequired(); l.Property(x=>x.Uom).HasColumnType("varbinary(258)").IsRequired();
        l.Property(x=>x.QuantityBits).HasColumnType("binary(16)").IsRequired();
        l.HasIndex(x=>new { x.FulfillmentId,x.SalesLineId }).IsUnique();
        l.HasOne<FulfillmentPlanRow>().WithMany().HasForeignKey(x=>x.FulfillmentId).OnDelete(DeleteBehavior.Restrict);
        var gate=modelBuilder.Entity<FulfillmentSourceLockRow>(); gate.ToTable("PlanningSourceLocks"); gate.HasKey(x=>new { x.Company,x.SalesOrderId });
        gate.Property(x=>x.Company).HasColumnType("varbinary(258)"); gate.Property(x=>x.SalesOrderId).HasColumnType("varbinary(258)");
        var counter=modelBuilder.Entity<FulfillmentNumberCounterRow>();
        counter.ToTable("FulfillmentNumberCounters",t=>t.HasCheckConstraint("CK_FulfillmentNumberCounters_Last","[LastNumber] > 0"));
        counter.HasKey(x=>x.Company); counter.Property(x=>x.Company).HasColumnType("varbinary(258)").ValueGeneratedNever();
        var documentCounter=modelBuilder.Entity<DeliveryDocumentNumberCounterRow>();
        documentCounter.ToTable("DeliveryDocumentNumberCounters",t=>t.HasCheckConstraint("CK_DeliveryDocumentNumberCounters_Last","[LastNumber] > 0"));
        documentCounter.HasKey(x=>x.Company); documentCounter.Property(x=>x.Company).HasColumnType("varbinary(258)").ValueGeneratedNever();
        var history=modelBuilder.Entity<FulfillmentWarehouseHistoryRow>(); history.ToTable("WarehouseHistory");
        history.HasKey(x=>new { x.FulfillmentId,x.Position }); history.Property(x=>x.FulfillmentId).HasColumnType("varbinary(258)");
        history.Property(x=>x.Previous).HasColumnType("varbinary(258)").IsRequired(); history.Property(x=>x.Current).HasColumnType("varbinary(258)").IsRequired(); history.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired();
        history.HasOne<FulfillmentPlanRow>().WithMany().HasForeignKey(x=>x.FulfillmentId).OnDelete(DeleteBehavior.Restrict);
        var destination=modelBuilder.Entity<FulfillmentDestinationHistoryRow>(); destination.ToTable("DestinationHistory");
        destination.HasKey(x=>new { x.FulfillmentId,x.Position }); destination.Property(x=>x.FulfillmentId).HasColumnType("varbinary(258)");
        destination.Property(x=>x.CurrentContext).IsRequired(); destination.Property(x=>x.CurrentAddress).IsRequired(); destination.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired();
        destination.HasOne<FulfillmentPlanRow>().WithMany().HasForeignKey(x=>x.FulfillmentId).OnDelete(DeleteBehavior.Restrict);
        var destinationRequest=modelBuilder.Entity<FulfillmentDestinationRequestRow>(); destinationRequest.ToTable("DestinationRequests");
        destinationRequest.HasKey(x=>new { x.Company,x.KeyHash }); destinationRequest.Property(x=>x.Company).HasColumnType("varbinary(258)"); destinationRequest.Property(x=>x.KeyHash).HasColumnType("binary(32)");
        destinationRequest.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired(); destinationRequest.Property(x=>x.FulfillmentId).HasColumnType("varbinary(258)").IsRequired();
        destinationRequest.Property(x=>x.KeyBytes).IsRequired(); destinationRequest.Property(x=>x.RequestBytes).IsRequired(); destinationRequest.Property(x=>x.ResultVersion).HasColumnType("binary(8)").IsRequired();
        destinationRequest.Property(x=>x.CurrentContext).IsRequired(); destinationRequest.Property(x=>x.CurrentAddress).IsRequired();
        destinationRequest.HasOne<FulfillmentPlanRow>().WithMany().HasForeignKey(x=>x.FulfillmentId).OnDelete(DeleteBehavior.Restrict);
        var cancellation=modelBuilder.Entity<FulfillmentCancellationRow>(); cancellation.ToTable("CancellationFacts"); cancellation.HasKey(x=>x.FulfillmentId);
        cancellation.Property(x=>x.FulfillmentId).HasColumnType("varbinary(258)"); cancellation.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired(); cancellation.Property(x=>x.Reason).IsRequired();
        cancellation.HasOne<FulfillmentPlanRow>().WithOne().HasForeignKey<FulfillmentCancellationRow>(x=>x.FulfillmentId).OnDelete(DeleteBehavior.Restrict);
        var delivery=modelBuilder.Entity<FulfillmentDeliveryRow>();
        delivery.ToTable("DeliveryFacts"); delivery.HasKey(x=>x.Id);
        delivery.Property(x=>x.Id).HasColumnType("varbinary(258)").ValueGeneratedNever();
        delivery.Property(x=>x.Company).HasColumnType("varbinary(258)").IsRequired();
        delivery.Property(x=>x.FulfillmentId).HasColumnType("varbinary(258)").IsRequired();
        delivery.Property(x=>x.DocumentId).HasColumnType("varbinary(258)").IsRequired();
        delivery.Property(x=>x.DocumentNumber).IsRequired(); delivery.Property(x=>x.DocumentNumberKeyHash).HasColumnType("binary(32)").IsRequired();
        delivery.Property(x=>x.Receiver).IsRequired(); delivery.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired(); delivery.Property(x=>x.Destination).IsRequired();
        delivery.HasIndex(x=>x.FulfillmentId).IsUnique(); delivery.HasIndex(x=>x.DocumentId).IsUnique(); delivery.HasIndex(x=>new { x.Company,x.DocumentNumberKeyHash }).IsUnique();
        delivery.HasOne<FulfillmentPlanRow>().WithOne().HasForeignKey<FulfillmentDeliveryRow>(x=>x.FulfillmentId).OnDelete(DeleteBehavior.Restrict);
        var deliveryRequest=modelBuilder.Entity<FulfillmentDeliveryRequestRow>(); deliveryRequest.ToTable("DeliveryRequests");
        deliveryRequest.HasKey(x=>new { x.Company,x.KeyHash }); deliveryRequest.Property(x=>x.Company).HasColumnType("varbinary(258)"); deliveryRequest.Property(x=>x.KeyHash).HasColumnType("binary(32)");
        deliveryRequest.Property(x=>x.KeyBytes).IsRequired(); deliveryRequest.Property(x=>x.RequestBytes).IsRequired(); deliveryRequest.Property(x=>x.DeliveryId).HasColumnType("varbinary(258)").IsRequired();
        deliveryRequest.Property(x=>x.ResultVersion).HasColumnType("binary(8)").IsRequired(); deliveryRequest.HasOne<FulfillmentDeliveryRow>().WithMany().HasForeignKey(x=>x.DeliveryId).OnDelete(DeleteBehavior.Restrict);
        var closedDelivery = modelBuilder.Entity<ClosedDeliveryKeyRow>();
        closedDelivery.ToTable("ClosedDeliveryKeys");
        closedDelivery.HasKey(x => new { x.Company, x.KeyHash });
        closedDelivery.Property(x => x.Company).HasColumnType("varbinary(258)");
        closedDelivery.Property(x => x.KeyHash).HasColumnType("binary(32)");
        closedDelivery.Property(x => x.KeyBytes).IsRequired();
        closedDelivery.Property(x => x.FulfillmentId).HasColumnType("varbinary(258)").IsRequired();
        var delivered=modelBuilder.Entity<FulfillmentDeliveryLineRow>(); delivered.ToTable("DeliveryLineFacts");
        delivered.HasKey(x=>new { x.DeliveryId,x.LineId }); delivered.Property(x=>x.DeliveryId).HasColumnType("varbinary(258)");
        delivered.Property(x=>x.LineId).HasColumnType("varbinary(258)"); delivered.Property(x=>x.SalesLineId).HasColumnType("varbinary(258)").IsRequired();
        delivered.Property(x=>x.Uom).HasColumnType("varbinary(258)").IsRequired(); delivered.Property(x=>x.QuantityBits).HasColumnType("binary(16)").IsRequired();
        delivered.HasIndex(x=>new { x.DeliveryId,x.Position }).IsUnique();
        delivered.HasOne<FulfillmentDeliveryRow>().WithMany().HasForeignKey(x=>x.DeliveryId).OnDelete(DeleteBehavior.Restrict);
        var shipment=modelBuilder.Entity<FulfillmentShipmentRow>(); shipment.ToTable("ShipmentFacts"); shipment.HasKey(x=>x.Id);
        shipment.Property(x=>x.Id).HasColumnType("varbinary(258)").ValueGeneratedNever(); shipment.Property(x=>x.Company).HasColumnType("varbinary(258)").IsRequired();
        shipment.Property(x=>x.FulfillmentId).HasColumnType("varbinary(258)").IsRequired(); shipment.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired(); shipment.Property(x=>x.Warehouse).HasColumnType("varbinary(258)").IsRequired(); shipment.Property(x=>x.Movement).IsRequired();
        shipment.HasIndex(x=>x.FulfillmentId).IsUnique(); shipment.HasOne<FulfillmentPlanRow>().WithOne().HasForeignKey<FulfillmentShipmentRow>(x=>x.FulfillmentId).OnDelete(DeleteBehavior.Restrict);
        var shipmentRequest=modelBuilder.Entity<FulfillmentShipmentRequestRow>(); shipmentRequest.ToTable("ShipmentRequests"); shipmentRequest.HasKey(x=>new { x.Company,x.KeyHash });
        shipmentRequest.Property(x=>x.Company).HasColumnType("varbinary(258)"); shipmentRequest.Property(x=>x.KeyHash).HasColumnType("binary(32)"); shipmentRequest.Property(x=>x.KeyBytes).IsRequired(); shipmentRequest.Property(x=>x.RequestBytes).IsRequired(); shipmentRequest.Property(x=>x.ShipmentId).HasColumnType("varbinary(258)").IsRequired(); shipmentRequest.Property(x=>x.ResultVersion).HasColumnType("binary(8)").IsRequired();
        shipmentRequest.HasOne<FulfillmentShipmentRow>().WithMany().HasForeignKey(x=>x.ShipmentId).OnDelete(DeleteBehavior.Restrict);
        var cancellationRequest=modelBuilder.Entity<FulfillmentCancellationRequestRow>(); cancellationRequest.ToTable("CancellationRequests"); cancellationRequest.HasKey(x=>new { x.Company,x.KeyHash });
        cancellationRequest.Property(x=>x.Company).HasColumnType("varbinary(258)"); cancellationRequest.Property(x=>x.KeyHash).HasColumnType("binary(32)"); cancellationRequest.Property(x=>x.KeyBytes).IsRequired(); cancellationRequest.Property(x=>x.RequestBytes).IsRequired(); cancellationRequest.Property(x=>x.FulfillmentId).HasColumnType("varbinary(258)").IsRequired(); cancellationRequest.Property(x=>x.ResultVersion).HasColumnType("binary(8)").IsRequired();
        cancellationRequest.HasOne<FulfillmentCancellationRow>().WithMany().HasForeignKey(x=>x.FulfillmentId).OnDelete(DeleteBehavior.Restrict);
    }
    private void ValidateOwnership()
    {
        ChangeTracker.DetectChanges();
        if(ChangeTracker.Entries<FulfillmentPlanRow>().Any(e=>e.State==EntityState.Deleted || (e.State==EntityState.Modified &&
            (e.Property(x=>x.Company).IsModified || e.Property(x=>x.SalesOrderId).IsModified || e.Property(x=>x.Number).IsModified || e.Property(x=>x.NumberKeyHash).IsModified))))
            throw new InvalidOperationException("Fulfillment identity and source ownership are immutable.");
        if(ChangeTracker.Entries<FulfillmentPlanLineRow>().Any(e=>e.State==EntityState.Modified && e.Property(x=>x.SalesLineId).IsModified))
            throw new InvalidOperationException("Fulfillment line provenance is immutable.");
        if(ChangeTracker.Entries<FulfillmentSourceLockRow>().Any(e=>e.State==EntityState.Deleted)) throw new InvalidOperationException("Planning source locks cannot be deleted.");
        if(ChangeTracker.Entries<FulfillmentCreateRequestRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Fulfillment creation outcomes are immutable.");
        if (ChangeTracker.Entries<ClosedFulfillmentCreateKeyRow>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) ||
            ChangeTracker.Entries<ClosedDeliveryKeyRow>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Closed Fulfillment creation keys are immutable.");
        if(ChangeTracker.Entries<FulfillmentNumberCounterRow>().Any(e=>e.State==EntityState.Deleted || (e.State==EntityState.Modified && e.Property(x=>x.LastNumber).CurrentValue<=e.Property(x=>x.LastNumber).OriginalValue)))
            throw new InvalidOperationException("Fulfillment number counters cannot decrease or be deleted.");
        if(ChangeTracker.Entries<DeliveryDocumentNumberCounterRow>().Any(e=>e.State==EntityState.Deleted || (e.State==EntityState.Modified && e.Property(x=>x.LastNumber).CurrentValue<=e.Property(x=>x.LastNumber).OriginalValue)))
            throw new InvalidOperationException("Delivery Document number counters cannot decrease or be deleted.");
        if(ChangeTracker.Entries<FulfillmentWarehouseHistoryRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Warehouse history is immutable.");
        if(ChangeTracker.Entries<FulfillmentDestinationRequestRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Destination request outcomes are immutable.");
        if(ChangeTracker.Entries<FulfillmentDestinationHistoryRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Destination history is immutable.");
        if(ChangeTracker.Entries<FulfillmentCancellationRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Cancellation facts are immutable.");
        if(ChangeTracker.Entries<FulfillmentDeliveryRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted) || ChangeTracker.Entries<FulfillmentDeliveryLineRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Delivery facts are immutable.");
        if(ChangeTracker.Entries<FulfillmentDeliveryRequestRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Delivery outcomes are immutable.");
        if(ChangeTracker.Entries<FulfillmentShipmentRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted) || ChangeTracker.Entries<FulfillmentShipmentRequestRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Shipment facts and outcomes are immutable.");
        if(ChangeTracker.Entries<FulfillmentCancellationRequestRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Cancellation outcomes are immutable.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { ValidateOwnership(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,CancellationToken cancellationToken=default) { ValidateOwnership(); return base.SaveChangesAsync(acceptAllChangesOnSuccess,cancellationToken); }
}
internal sealed class FulfillmentPlanRow { public byte[] Id {get;set;}=[]; public byte[] Company {get;set;}=[]; public byte[] SalesOrderId {get;set;}=[]; public string Number {get;set;}=""; public byte[] NumberKeyHash {get;set;}=[]; public byte[] WarehouseId {get;set;}=[]; public int State {get;set;} public byte[]? DestinationContext {get;set;} public byte[]? Destination {get;set;} public byte[] Version {get;set;}=[]; }
internal sealed class FulfillmentCreateRequestRow { public byte[] Company {get;set;}=[]; public byte[] KeyHash {get;set;}=[]; public byte[] KeyBytes {get;set;}=[]; public byte[] RequestBytes {get;set;}=[]; public byte[] FulfillmentId {get;set;}=[]; public byte[] Outcome {get;set;}=[]; public byte[] ResultVersion {get;set;}=[]; }
internal sealed class FulfillmentPlanLineRow { public byte[] FulfillmentId {get;set;}=[]; public byte[] Id {get;set;}=[]; public int Position {get;set;} public byte[] SalesLineId {get;set;}=[]; public byte[] QuantityBits {get;set;}=[]; public byte[] Uom {get;set;}=[]; }
internal sealed class FulfillmentSourceLockRow { public byte[] Company {get;set;}=[]; public byte[] SalesOrderId {get;set;}=[]; public long Revision {get;set;} }
internal sealed class FulfillmentNumberCounterRow { public byte[] Company {get;set;}=[]; public long LastNumber {get;set;} }
internal sealed class DeliveryDocumentNumberCounterRow { public byte[] Company {get;set;}=[]; public long LastNumber {get;set;} }
internal sealed class FulfillmentWarehouseHistoryRow { public byte[] FulfillmentId {get;set;}=[]; public int Position {get;set;} public byte[] Previous {get;set;}=[]; public byte[] Current {get;set;}=[]; public byte[] Actor {get;set;}=[]; public DateTimeOffset At {get;set;} }
internal sealed class FulfillmentDestinationHistoryRow { public byte[] FulfillmentId {get;set;}=[]; public int Position {get;set;} public byte[]? PreviousContext {get;set;} public byte[]? PreviousAddress {get;set;} public byte[] CurrentContext {get;set;}=[]; public byte[] CurrentAddress {get;set;}=[]; public byte[] Actor {get;set;}=[]; public DateTimeOffset At {get;set;} }
internal sealed class FulfillmentCancellationRow { public byte[] FulfillmentId {get;set;}=[]; public byte[] Actor {get;set;}=[]; public DateTimeOffset At {get;set;} public string Reason {get;set;}=""; }
internal sealed class FulfillmentDeliveryRow { public byte[] Id {get;set;}=[]; public byte[] Company {get;set;}=[]; public byte[] FulfillmentId {get;set;}=[]; public byte[] DocumentId {get;set;}=[]; public string DocumentNumber {get;set;}=""; public byte[] DocumentNumberKeyHash {get;set;}=[]; public string Receiver {get;set;}=""; public byte[] Actor {get;set;}=[]; public DateTimeOffset OccurredAt {get;set;} public byte[] Destination {get;set;}=[]; }
internal sealed class FulfillmentDeliveryRequestRow { public byte[] Company {get;set;}=[]; public byte[] KeyHash {get;set;}=[]; public byte[] KeyBytes {get;set;}=[]; public byte[] RequestBytes {get;set;}=[]; public byte[] DeliveryId {get;set;}=[]; public byte[] ResultVersion {get;set;}=[]; }
internal sealed class FulfillmentDeliveryLineRow { public byte[] DeliveryId {get;set;}=[]; public byte[] LineId {get;set;}=[]; public int Position {get;set;} public byte[] SalesLineId {get;set;}=[]; public byte[] QuantityBits {get;set;}=[]; public byte[] Uom {get;set;}=[]; }
internal sealed class FulfillmentShipmentRow { public byte[] Id {get;set;}=[]; public byte[] Company {get;set;}=[]; public byte[] FulfillmentId {get;set;}=[]; public byte[] Warehouse {get;set;}=[]; public byte[] Actor {get;set;}=[]; public DateTimeOffset OccurredAt {get;set;} public string Movement {get;set;}=""; public string? Carrier {get;set;} public string? Tracking {get;set;} public string? Route {get;set;} }
internal sealed class FulfillmentShipmentRequestRow { public byte[] Company {get;set;}=[]; public byte[] KeyHash {get;set;}=[]; public byte[] KeyBytes {get;set;}=[]; public byte[] RequestBytes {get;set;}=[]; public byte[] ShipmentId {get;set;}=[]; public byte[] ResultVersion {get;set;}=[]; }
internal sealed class FulfillmentCancellationRequestRow { public byte[] Company {get;set;}=[]; public byte[] KeyHash {get;set;}=[]; public byte[] KeyBytes {get;set;}=[]; public byte[] RequestBytes {get;set;}=[]; public byte[] FulfillmentId {get;set;}=[]; public byte[] ResultVersion {get;set;}=[]; }

internal sealed class FulfillmentDestinationRequestRow { public byte[] Company {get;set;}=[]; public byte[] KeyHash {get;set;}=[]; public byte[] KeyBytes {get;set;}=[]; public byte[] Actor {get;set;}=[]; public byte[] FulfillmentId {get;set;}=[]; public byte[] RequestBytes {get;set;}=[]; public byte[] ResultVersion {get;set;}=[]; public byte[]? PreviousContext {get;set;} public byte[]? PreviousAddress {get;set;} public byte[] CurrentContext {get;set;}=[]; public byte[] CurrentAddress {get;set;}=[]; public int? HistoryPosition {get;set;} public DateTimeOffset RecordedAt {get;set;} }
