using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Sales.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Sales.Persistence;

// Isolated candidate. Not registered in the host; no production operations are enabled.
public sealed class SalesOrderPersistenceContext(DbContextOptions<SalesOrderPersistenceContext> options) : DbContext(options)
{
    internal DbSet<SalesOrderHeader> Headers => Set<SalesOrderHeader>();
    internal DbSet<SalesOrderLine> Lines => Set<SalesOrderLine>();
    internal DbSet<SalesNumberCounter> Counters => Set<SalesNumberCounter>();
    internal DbSet<SalesCreateRequest> Requests => Set<SalesCreateRequest>();
    internal DbSet<CustomerCreateIntentRow> CustomerCreateIntents => Set<CustomerCreateIntentRow>();
    internal DbSet<CustomerCreateEnvironmentRow> CustomerCreateEnvironments => Set<CustomerCreateEnvironmentRow>();
    internal DbSet<SalesAcceptanceRequest> AcceptanceRequests => Set<SalesAcceptanceRequest>();
    internal DbSet<ClosedAcceptanceKey> ClosedAcceptanceKeys => Set<ClosedAcceptanceKey>();
    internal DbSet<SalesMaterialRequest> MaterialRequests => Set<SalesMaterialRequest>();
    internal DbSet<SalesOrderFact> Facts => Set<SalesOrderFact>();
    internal DbSet<SalesDraftHeader> DraftHeaders => Set<SalesDraftHeader>();
    internal DbSet<SalesDraftLine> DraftLines => Set<SalesDraftLine>();
    internal DbSet<SalesDraftNumberCounter> DraftNumberCounters => Set<SalesDraftNumberCounter>();
    internal DbSet<SalesCommitmentRow> Commitments => Set<SalesCommitmentRow>();
    internal DbSet<SalesCommitmentLineRow> CommitmentLines => Set<SalesCommitmentLineRow>();
    internal DbSet<SalesCheckpointCoverageRow> CheckpointCoverage => Set<SalesCheckpointCoverageRow>();
    internal DbSet<CheckpointApprovalPolicyRow> CheckpointApprovalPolicies => Set<CheckpointApprovalPolicyRow>();
    internal DbSet<ApprovalPolicyManifestRow> ApprovalPolicyManifests => Set<ApprovalPolicyManifestRow>();
    internal DbSet<ApprovalPolicyItemRow> ApprovalPolicyItems => Set<ApprovalPolicyItemRow>();
    internal DbSet<WorkflowRequestRow> WorkflowRequests => Set<WorkflowRequestRow>();
    internal DbSet<WorkflowDecisionRow> WorkflowDecisions => Set<WorkflowDecisionRow>();
    internal DbSet<WorkflowRevocationRow> WorkflowRevocations => Set<WorkflowRevocationRow>();
    internal DbSet<CheckpointReservationPolicyRow> CheckpointReservationPolicies => Set<CheckpointReservationPolicyRow>();
    internal DbSet<SalesTerminationRow> Terminations => Set<SalesTerminationRow>();
    internal DbSet<SalesFinalizationRow> Finalizations => Set<SalesFinalizationRow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("sales");
        var h = model.Entity<SalesOrderHeader>();
        h.Property(x => x.Notes).HasColumnType("nvarchar(max)");
        h.Property(x => x.AcceptedPricing).HasColumnType("nvarchar(max)");
        h.ToTable("CustomerOrders", t => { t.HasCheckConstraint("CK_CustomerOrders_Sequence", "[NumberSequence] > 0"); t.HasCheckConstraint("CK_CustomerOrders_State", "[State] IN (0,1,2)"); });
        h.HasKey(x => x.Id);
        h.Property(x => x.Id).HasColumnType("varbinary(258)").ValueGeneratedNever();
        h.Property(x => x.Company).HasColumnType("varbinary(258)").IsRequired();
        h.Property(x => x.Relationship).HasColumnType("varbinary(258)").IsRequired();
        h.Property(x => x.Version).IsRowVersion();
        h.HasIndex(x => new { x.Company, x.NumberSequence }).IsUnique();
        var l = model.Entity<SalesOrderLine>();
        l.ToTable("CustomerOrderLines"); l.HasKey(x => new { x.OrderId, x.Position });
        l.Property(x => x.OrderId).HasColumnType("varbinary(258)");
        l.Property(x => x.LineId).HasColumnType("varbinary(258)").IsRequired();
        l.Property(x => x.Product).HasColumnType("varbinary(258)").IsRequired();
        l.Property(x => x.Uom).HasColumnType("varbinary(258)").IsRequired();
        l.Property(x => x.QuantityBits).HasColumnType("binary(16)").IsRequired();
        l.Property(x => x.BundleCode).HasMaxLength(100);
        l.Property(x => x.BundleName).HasMaxLength(200);
        l.HasIndex(x => new { x.OrderId, x.LineId }).IsUnique();
        l.HasOne<SalesOrderHeader>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        var c = model.Entity<SalesNumberCounter>();
        c.ToTable("CustomerOrderNumberCounters", t => t.HasCheckConstraint("CK_CustomerOrderNumberCounters_Last", "[LastNumber] > 0"));
        c.HasKey(x => x.Company); c.Property(x => x.Company).HasColumnType("varbinary(258)").ValueGeneratedNever();
        var r = model.Entity<SalesCreateRequest>();
        r.ToTable("CustomerOrderCreateRequests"); r.HasKey(x => new { x.Company, x.KeyHash });
        r.Property(x => x.Company).HasColumnType("varbinary(258)"); r.Property(x => x.KeyHash).HasColumnType("binary(32)");
        r.Property(x => x.KeyBytes).HasColumnType("varbinary(max)").IsRequired(); r.Property(x => x.RequestBytes).HasColumnType("varbinary(max)").IsRequired();
        r.Property(x => x.OrderId).HasColumnType("varbinary(258)").IsRequired();
        r.Property(x => x.OriginalVersion).HasColumnType("binary(8)"); r.Property(x=>x.Actor).HasColumnType("varbinary(258)");
        r.HasOne<SalesOrderHeader>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        var intent = model.Entity<CustomerCreateIntentRow>();
        intent.ToTable("CustomerCreateIntents", t => {
            t.HasCheckConstraint("CK_CustomerCreateIntents_State", "[State] IN (0,1,2)");
            t.HasCheckConstraint("CK_CustomerCreateIntents_Generation", "[Generation] >= 0");
            t.HasCheckConstraint("CK_CustomerCreateIntents_Evidence", "([State] IN (0,1) AND [RequestBytes] IS NOT NULL AND [BindingVersion] IS NOT NULL) OR [State] = 2");
        });
        intent.HasKey(x => new { x.Company, x.KeyHash });
        intent.Property(x => x.Company).HasColumnType("varbinary(258)");
        intent.Property(x => x.KeyHash).HasColumnType("binary(32)");
        intent.Property(x => x.KeyBytes).HasColumnType("varbinary(max)").IsRequired();
        intent.Property(x => x.Actor).HasColumnType("varbinary(258)").IsRequired();
        intent.Property(x => x.RequestBytes).HasColumnType("varbinary(max)");
        intent.Property(x => x.ReconciledBy).HasColumnType("varbinary(258)");
        var environment = model.Entity<CustomerCreateEnvironmentRow>();
        environment.ToTable("CustomerCreateEnvironment", t => t.HasCheckConstraint("CK_CustomerCreateEnvironment_Singleton", "[Id] = 1"));
        environment.HasKey(x => x.Id);
        environment.Property(x => x.Id).ValueGeneratedNever();
        environment.Property(x => x.UpdatedBy).HasColumnType("varbinary(258)").IsRequired();
        var ar = model.Entity<SalesAcceptanceRequest>();
        ar.ToTable("CustomerOrderAcceptanceRequests"); ar.HasKey(x => new { x.Company, x.KeyHash });
        ar.Property(x => x.Company).HasColumnType("varbinary(258)"); ar.Property(x => x.KeyHash).HasColumnType("binary(32)");
        ar.Property(x => x.KeyBytes).HasColumnType("varbinary(max)").IsRequired(); ar.Property(x => x.RequestBytes).HasColumnType("varbinary(max)").IsRequired();
        ar.Property(x => x.OrderId).HasColumnType("varbinary(258)").IsRequired(); ar.Property(x => x.ResultVersion).HasColumnType("binary(8)").IsRequired();
        ar.HasOne<SalesOrderHeader>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        var closedAcceptance = model.Entity<ClosedAcceptanceKey>();
        closedAcceptance.ToTable("ClosedCustomerOrderAcceptanceKeys");
        closedAcceptance.HasKey(x => new { x.Company, x.KeyHash });
        closedAcceptance.Property(x => x.Company).HasColumnType("varbinary(258)");
        closedAcceptance.Property(x => x.KeyHash).HasColumnType("binary(32)");
        closedAcceptance.Property(x => x.KeyBytes).HasColumnType("varbinary(max)").IsRequired();
        closedAcceptance.Property(x => x.RequestBytes).HasColumnType("varbinary(max)").IsRequired();
        closedAcceptance.Property(x => x.OrderId).HasColumnType("varbinary(258)").IsRequired();
        closedAcceptance.Property(x => x.Actor).HasColumnType("varbinary(258)").IsRequired();
        closedAcceptance.HasOne<SalesOrderHeader>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        var mr=model.Entity<SalesMaterialRequest>();
        mr.ToTable("SalesMaterialRequests"); mr.HasKey(x=>new { x.Company,x.Action,x.KeyHash });
        mr.Property(x=>x.Company).HasColumnType("varbinary(258)"); mr.Property(x=>x.KeyHash).HasColumnType("binary(32)");
        mr.Property(x=>x.KeyBytes).HasColumnType("varbinary(max)").IsRequired(); mr.Property(x=>x.RequestBytes).HasColumnType("varbinary(max)").IsRequired();
        mr.Property(x=>x.Actor).HasColumnType("varbinary(258)");
        mr.Property(x=>x.Outcome).HasColumnType("varbinary(max)").IsRequired(); mr.Property(x=>x.ResultVersion).IsRequired();
        var f = model.Entity<SalesOrderFact>();
        f.ToTable("CustomerOrderHistory", t => t.HasCheckConstraint("CK_CustomerOrderHistory_State", "[State] IN (1,2)"));
        f.HasKey(x => x.Id); f.Property(x => x.OrderId).HasColumnType("varbinary(258)").IsRequired();
        f.Property(x => x.Actor).HasColumnType("varbinary(258)").IsRequired();
        f.HasOne<SalesOrderHeader>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        var sh = model.Entity<SalesDraftHeader>();
        sh.Property(x => x.DiscountBits).HasColumnType("varbinary(16)");
        sh.ToTable("SalesOrders", t => t.HasCheckConstraint("CK_SalesOrders_Source", "([SourceKind] = 0 AND [SourceOrder] IS NULL) OR ([SourceKind] = 1 AND [SourceOrder] IS NOT NULL)"));
        sh.HasKey(x => x.Id);
        sh.Property(x => x.Id).HasColumnType("varbinary(258)").ValueGeneratedNever();
        sh.Property(x => x.Company).HasColumnType("varbinary(258)").IsRequired();
        sh.Property(x => x.Relationship).HasColumnType("varbinary(258)").IsRequired();
        sh.Property(x => x.SourceOrder).HasColumnType("varbinary(258)");
        sh.Property(x => x.Number).IsRequired();
        sh.Property(x => x.NumberKeyHash).HasColumnType("binary(32)").IsRequired();
        sh.Property(x => x.Version).IsRowVersion();
        sh.HasIndex(x => new { x.Company, x.SourceOrder }).IsUnique().HasFilter("[SourceOrder] IS NOT NULL");
        sh.HasIndex(x => new { x.Company, x.NumberKeyHash }).IsUnique();
        var sc = model.Entity<SalesDraftNumberCounter>();
        sc.ToTable("SalesOrderNumberCounters", t => t.HasCheckConstraint("CK_SalesOrderNumberCounters_Last", "[LastNumber] > 0"));
        sc.HasKey(x => x.Company);
        sc.Property(x => x.Company).HasColumnType("varbinary(258)").ValueGeneratedNever();
        var sl = model.Entity<SalesDraftLine>();
        sl.ToTable("SalesOrderLines", t => t.HasCheckConstraint("CK_SalesOrderLines_Money", "([PriceBits] IS NULL AND [Currency] IS NULL) OR ([PriceBits] IS NOT NULL AND [Currency] IS NOT NULL)"));
        sl.HasKey(x => new { x.OrderId, x.LineId });
        sl.Property(x => x.OrderId).HasColumnType("varbinary(258)");
        sl.Property(x => x.LineId).HasColumnType("varbinary(258)");
        sl.Property(x => x.SourceLine).HasColumnType("varbinary(258)");
        sl.Property(x => x.Product).HasColumnType("varbinary(258)").IsRequired();
        sl.Property(x => x.Uom).HasColumnType("varbinary(258)").IsRequired();
        sl.Property(x => x.QuantityBits).HasColumnType("binary(16)").IsRequired();
        sl.Property(x => x.PriceBits).HasColumnType("binary(16)");
        sl.HasOne<SalesDraftHeader>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        var commitment = model.Entity<SalesCommitmentRow>();
        commitment.Property(x => x.DiscountBits).HasColumnType("varbinary(16)");
        commitment.ToTable("SalesOrderCommitments"); commitment.HasKey(x => x.OrderId);
        commitment.Property(x => x.OrderId).HasColumnType("varbinary(258)");
        commitment.Property(x => x.Actor).HasColumnType("varbinary(258)").IsRequired();
        commitment.Property(x => x.PartyId).HasColumnType("varbinary(258)").IsRequired();
        commitment.HasOne<SalesDraftHeader>().WithOne().HasForeignKey<SalesCommitmentRow>(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        var fact = model.Entity<SalesCommitmentLineRow>();
        fact.ToTable("SalesOrderCommitmentLines"); fact.HasKey(x => new { x.OrderId, x.LineId });
        fact.Property(x => x.OrderId).HasColumnType("varbinary(258)"); fact.Property(x => x.LineId).HasColumnType("varbinary(258)");
        fact.Property(x => x.SourceLine).HasColumnType("varbinary(258)"); fact.Property(x => x.Product).HasColumnType("varbinary(258)").IsRequired();
        fact.Property(x => x.Uom).HasColumnType("varbinary(258)").IsRequired(); fact.Property(x => x.QuantityBits).HasColumnType("binary(16)").IsRequired();
        fact.Property(x => x.PriceBits).HasColumnType("binary(16)").IsRequired(); fact.Property(x => x.Currency).IsRequired();
        fact.HasOne<SalesCommitmentRow>().WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        var coverage = model.Entity<SalesCheckpointCoverageRow>();
        coverage.ToTable("CheckpointCommitmentCoverage"); coverage.HasKey(x => x.OrderId);
        coverage.Property(x => x.OrderId).HasColumnType("varbinary(258)");
        coverage.Property(x => x.Version).HasColumnType("binary(8)").IsRequired();
        coverage.Property(x => x.SnapshotHash).HasColumnType("binary(32)").IsRequired();
        coverage.HasOne<SalesCommitmentRow>().WithOne().HasForeignKey<SalesCheckpointCoverageRow>(x => x.OrderId).OnDelete(DeleteBehavior.Restrict);
        var termination=model.Entity<SalesTerminationRow>(); termination.ToTable("TerminationFacts"); termination.HasKey(x=>x.Id);
        termination.Property(x=>x.Id).HasColumnType("varbinary(258)").ValueGeneratedNever(); termination.Property(x=>x.Company).HasColumnType("varbinary(258)").IsRequired(); termination.Property(x=>x.OrderId).HasColumnType("varbinary(258)").IsRequired(); termination.Property(x=>x.LineId).HasColumnType("varbinary(258)").IsRequired(); termination.Property(x=>x.Product).HasColumnType("varbinary(258)").IsRequired(); termination.Property(x=>x.Uom).HasColumnType("varbinary(258)").IsRequired(); termination.Property(x=>x.AmountBits).HasColumnType("binary(16)").IsRequired(); termination.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired(); termination.Property(x=>x.Reason).IsRequired(); termination.Property(x=>x.SourceAction).HasColumnType("varchar(32)").IsRequired(); termination.Property(x=>x.PreviousVersion).HasColumnType("binary(8)").IsRequired(); termination.Property(x=>x.ResultVersion).HasColumnType("binary(8)").IsRequired();
        termination.HasIndex(x=>new { x.Company,x.OrderId,x.Sequence }).IsUnique(); termination.HasOne<SalesCommitmentRow>().WithMany().HasForeignKey(x=>x.OrderId).OnDelete(DeleteBehavior.Restrict);
        var finalization=model.Entity<SalesFinalizationRow>();finalization.ToTable("FinalizationFacts",t=>t.HasCheckConstraint("CK_FinalizationFacts_State","[State] IN (2,3)"));finalization.HasKey(x=>x.OrderId);
        finalization.Property(x=>x.OrderId).HasColumnType("varbinary(258)");finalization.Property(x=>x.Company).HasColumnType("varbinary(258)").IsRequired();finalization.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired();finalization.Property(x=>x.PreviousVersion).HasColumnType("binary(8)").IsRequired();finalization.Property(x=>x.ResultVersion).HasColumnType("binary(8)").IsRequired();finalization.HasOne<SalesCommitmentRow>().WithOne().HasForeignKey<SalesFinalizationRow>(x=>x.OrderId).OnDelete(DeleteBehavior.Restrict);
        // Configuration owns this table. Rows are an append-only policy history;
        // absence means the approved initial no-custom-prerequisite default.
        var policy=model.Entity<CheckpointApprovalPolicyRow>();
        policy.ToTable("CheckpointApprovalPolicyHistory","configuration");
        policy.HasKey(x=>new { x.Company,x.Action,x.Revision });
        policy.Property(x=>x.Company).HasColumnType("varbinary(258)");
        policy.Property(x=>x.Action).HasColumnType("varchar(32)");
        policy.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired();
        var manifest=model.Entity<ApprovalPolicyManifestRow>(); manifest.ToTable("CheckpointApprovalPolicyManifests","configuration",t=>t.HasCheckConstraint("CK_ApprovalPolicyManifest_Count","[ItemCount] >= 0")); manifest.HasKey(x=>new{x.Company,x.Action,x.Revision}); manifest.Property(x=>x.Company).HasColumnType("varbinary(258)"); manifest.Property(x=>x.Action).HasColumnType("varchar(32)"); manifest.HasOne<CheckpointApprovalPolicyRow>().WithOne().HasForeignKey<ApprovalPolicyManifestRow>(x=>new{x.Company,x.Action,x.Revision}).OnDelete(DeleteBehavior.Restrict);
        var item=model.Entity<ApprovalPolicyItemRow>(); item.ToTable("CheckpointApprovalPolicyItems","configuration",t=>t.HasCheckConstraint("CK_ApprovalPolicyItem_Type","[Kind] = 1")); item.HasKey(x=>new{x.Company,x.Action,x.Revision,x.Prerequisite}); item.Property(x=>x.Company).HasColumnType("varbinary(258)");item.Property(x=>x.Action).HasColumnType("varchar(32)");item.Property(x=>x.Prerequisite).HasColumnType("varchar(64)");item.HasOne<ApprovalPolicyManifestRow>().WithMany().HasForeignKey(x=>new{x.Company,x.Action,x.Revision}).OnDelete(DeleteBehavior.Restrict);
        var wr=model.Entity<WorkflowRequestRow>(); wr.ToTable("MaterialRequests","workflow"); wr.HasKey(x=>new {x.Company,x.Operation,x.KeyHash});
        wr.Property(x=>x.Company).HasColumnType("varbinary(258)"); wr.Property(x=>x.Operation).HasColumnType("varchar(32)"); wr.Property(x=>x.KeyHash).HasColumnType("binary(32)"); wr.Property(x=>x.KeyBytes).HasColumnType("varbinary(max)").IsRequired(); wr.Property(x=>x.RequestBytes).HasColumnType("varbinary(max)").IsRequired(); wr.Property(x=>x.Outcome).HasColumnType("varbinary(max)").IsRequired();
        var wd=model.Entity<WorkflowDecisionRow>(); wd.ToTable("Decisions","workflow",t=>t.HasCheckConstraint("CK_WorkflowDecisions_Value","[Decision] IN (0,1)")); wd.HasKey(x=>x.Id); wd.Property(x=>x.Id).HasColumnType("varbinary(258)").ValueGeneratedNever(); wd.Property(x=>x.Company).HasColumnType("varbinary(258)").IsRequired(); wd.Property(x=>x.Target).HasColumnType("varbinary(258)").IsRequired(); wd.Property(x=>x.Action).HasColumnType("varchar(32)").IsRequired(); wd.Property(x=>x.Prerequisite).HasColumnType("varchar(64)"); wd.Property(x=>x.Context).HasColumnType("varbinary(max)").IsRequired(); wd.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired(); wd.HasIndex(x=>new {x.Company,x.Action,x.Target,x.Sequence}).IsUnique();
        var wv=model.Entity<WorkflowRevocationRow>(); wv.ToTable("Revocations","workflow"); wv.HasKey(x=>x.DecisionId); wv.Property(x=>x.DecisionId).HasColumnType("varbinary(258)"); wv.Property(x=>x.Company).HasColumnType("varbinary(258)").IsRequired(); wv.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired(); wv.HasOne<WorkflowDecisionRow>().WithOne().HasForeignKey<WorkflowRevocationRow>(x=>x.DecisionId).OnDelete(DeleteBehavior.Restrict); wv.HasIndex(x=>new {x.Company,x.DecisionId});
        var reservationPolicy=model.Entity<CheckpointReservationPolicyRow>();
        reservationPolicy.ToTable("CheckpointReservationPolicyHistory","configuration");
        reservationPolicy.HasKey(x=>new { x.Company,x.Revision });
        reservationPolicy.Property(x=>x.Company).HasColumnType("varbinary(258)");
        reservationPolicy.Property(x=>x.Actor).HasColumnType("varbinary(258)").IsRequired();
    }

    private void ValidateImmutability()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries<SalesOrderFact>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) ||
            ChangeTracker.Entries<SalesCreateRequest>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) ||
            ChangeTracker.Entries<SalesAcceptanceRequest>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) ||
            ChangeTracker.Entries<ClosedAcceptanceKey>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) ||
            ChangeTracker.Entries<SalesMaterialRequest>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) ||
            ChangeTracker.Entries<SalesOrderHeader>().Any(e => e.State == EntityState.Deleted ||
                (e.State == EntityState.Modified && (e.Property(x => x.Company).IsModified || e.Property(x => x.NumberSequence).IsModified || e.Property(x => x.Notes).IsModified || (e.Property(x => x.AcceptedPricing).IsModified && (e.Property(x => x.State).OriginalValue != 0 || e.Entity.State != 1))))))
            throw new InvalidOperationException("Order number ownership, history and creation outcomes are immutable.");
        if (ChangeTracker.Entries<SalesNumberCounter>().Any(e => e.State == EntityState.Deleted ||
            (e.State == EntityState.Modified && e.Property(x => x.LastNumber).CurrentValue <= e.Property(x => x.LastNumber).OriginalValue)))
            throw new InvalidOperationException("Customer Order counters cannot decrease or be deleted.");
        if (ChangeTracker.Entries<SalesDraftHeader>().Any(e => e.State == EntityState.Deleted ||
            (e.State == EntityState.Modified && (e.Property(x => x.Company).IsModified || e.Property(x => x.Number).IsModified || e.Property(x => x.NumberKeyHash).IsModified || e.Property(x => x.SourceKind).IsModified || e.Property(x => x.SourceOrder).IsModified || e.Property(x => x.DiscountBits).IsModified))))
            throw new InvalidOperationException("Sales Order identity, number and source ownership are immutable.");
        if (ChangeTracker.Entries<SalesDraftNumberCounter>().Any(e => e.State == EntityState.Deleted ||
            (e.State == EntityState.Modified && e.Property(x => x.LastNumber).CurrentValue <= e.Property(x => x.LastNumber).OriginalValue)))
            throw new InvalidOperationException("Sales Order number counters cannot decrease or be deleted.");
        if (ChangeTracker.Entries<SalesDraftLine>().Any(e => e.State == EntityState.Modified && e.Property(x => x.SourceLine).IsModified))
            throw new InvalidOperationException("Sales Order line provenance is immutable.");
        if (ChangeTracker.Entries<SalesCommitmentRow>().Any(e => e.State is EntityState.Modified or EntityState.Deleted) ||
            ChangeTracker.Entries<SalesCommitmentLineRow>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Sales commitment facts are immutable.");
        if (ChangeTracker.Entries<SalesCheckpointCoverageRow>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Checkpoint commitment coverage is immutable.");
        if (ChangeTracker.Entries<SalesTerminationRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Termination facts are immutable.");
        if (ChangeTracker.Entries<SalesFinalizationRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Sales finalization is immutable.");
        if (ChangeTracker.Entries<CheckpointApprovalPolicyRow>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Checkpoint policy history is immutable.");
        if (ChangeTracker.Entries<ApprovalPolicyManifestRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted) || ChangeTracker.Entries<ApprovalPolicyItemRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Approval policy revisions are immutable.");
        if (ChangeTracker.Entries<WorkflowRequestRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted) || ChangeTracker.Entries<WorkflowDecisionRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted) || ChangeTracker.Entries<WorkflowRevocationRow>().Any(e=>e.State is EntityState.Modified or EntityState.Deleted)) throw new InvalidOperationException("Workflow facts and replay outcomes are immutable.");
        if (ChangeTracker.Entries<CheckpointReservationPolicyRow>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Checkpoint reservation policy history is immutable.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { ValidateImmutability(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    { ValidateImmutability(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken); }
}

internal sealed class SalesOrderHeader { public byte[] Id { get; set; } = []; public byte[] Company { get; set; } = []; public byte[] Relationship { get; set; } = []; public long NumberSequence { get; set; } public string? Notes { get; set; } public string? AcceptedPricing { get; set; } public int State { get; set; } public byte[] Version { get; set; } = []; }
internal sealed class SalesOrderLine
{
    public byte[] OrderId { get; set; } = [];
    public int Position { get; set; }
    public byte[] LineId { get; set; } = [];
    public byte[] Product { get; set; } = [];
    public byte[] Uom { get; set; } = [];
    public byte[] QuantityBits { get; set; } = [];
    public Guid? BundleGroupId { get; set; }
    public string? BundleCode { get; set; }
    public string? BundleName { get; set; }

    internal CustomerOrderBundle? ReadBundle() =>
        BundleGroupId is null && BundleCode is null && BundleName is null ? null :
        new(BundleGroupId ?? Guid.Empty, BundleCode!, BundleName!);
}
internal sealed class SalesNumberCounter { public byte[] Company { get; set; } = []; public long LastNumber { get; set; } }
internal sealed class SalesCreateRequest { public byte[] Company { get; set; } = []; public byte[] KeyHash { get; set; } = []; public byte[] KeyBytes { get; set; } = []; public byte[] RequestBytes { get; set; } = []; public byte[] OrderId { get; set; } = []; public byte[]? OriginalVersion { get; set; } public byte[]? Actor { get; set; } public DateTimeOffset CommittedAt { get; set; } }
// State 0=prepared, 1=committed, 2=fenced. Not active until all writers are guarded.
internal sealed class CustomerCreateIntentRow { public byte[] Company { get; set; } = []; public byte[] KeyHash { get; set; } = []; public byte[] KeyBytes { get; set; } = []; public byte[] Actor { get; set; } = []; public byte[]? RequestBytes { get; set; } public int? BindingVersion { get; set; } public Guid EnvironmentId { get; set; } public long Generation { get; set; } public int State { get; set; } public DateTimeOffset CreatedAt { get; set; } public DateTimeOffset? ReconciledAt { get; set; } public byte[]? ReconciledBy { get; set; } }
internal sealed class CustomerCreateEnvironmentRow { public int Id { get; set; } public Guid Generation { get; set; } public bool Active { get; set; } public DateTimeOffset UpdatedAt { get; set; } public byte[] UpdatedBy { get; set; } = []; }
internal sealed class SalesAcceptanceRequest { public byte[] Company { get; set; } = []; public byte[] KeyHash { get; set; } = []; public byte[] KeyBytes { get; set; } = []; public byte[] RequestBytes { get; set; } = []; public byte[] OrderId { get; set; } = []; public byte[] ResultVersion { get; set; } = []; public DateTimeOffset CommittedAt { get; set; } }
internal sealed class ClosedAcceptanceKey { public byte[] Company { get; set; } = []; public byte[] KeyHash { get; set; } = []; public byte[] KeyBytes { get; set; } = []; public byte[] RequestBytes { get; set; } = []; public byte[] OrderId { get; set; } = []; public byte[] Actor { get; set; } = []; public DateTimeOffset ClosedAt { get; set; } }
internal sealed class SalesMaterialRequest { public byte[] Company { get; set; } = []; public int Action { get; set; } public byte[] KeyHash { get; set; } = []; public byte[] KeyBytes { get; set; } = []; public byte[] RequestBytes { get; set; } = []; public byte[] Outcome { get; set; } = []; public string ResultVersion { get; set; } = ""; public DateTimeOffset CommittedAt { get; set; } public byte[]? Actor { get; set; } }
internal sealed class SalesOrderFact { public long Id { get; set; } public byte[] OrderId { get; set; } = []; public int State { get; set; } public byte[] Actor { get; set; } = []; public DateTimeOffset At { get; set; } public string? Reason { get; set; } }
internal sealed class SalesDraftHeader { public byte[] Id { get; set; } = []; public byte[] Company { get; set; } = []; public string Number { get; set; } = ""; public byte[] NumberKeyHash { get; set; } = []; public int SourceKind { get; set; } public byte[]? SourceOrder { get; set; } public byte[]? DiscountBits { get; set; } public byte[] Relationship { get; set; } = []; public int State { get; set; } public byte[] Version { get; set; } = []; }
internal sealed class SalesDraftLine { public byte[] OrderId { get; set; } = []; public byte[] LineId { get; set; } = []; public int Position { get; set; } public byte[]? SourceLine { get; set; } public byte[] Product { get; set; } = []; public byte[] Uom { get; set; } = []; public byte[] QuantityBits { get; set; } = []; public byte[]? PriceBits { get; set; } public string? Currency { get; set; } }
internal sealed class SalesDraftNumberCounter { public byte[] Company { get; set; } = []; public long LastNumber { get; set; } }
internal sealed class SalesCommitmentRow { public byte[]? DiscountBits { get; set; } public byte[] OrderId { get; set; } = []; public byte[] Actor { get; set; } = []; public DateTimeOffset At { get; set; } public int PartyKind { get; set; } public byte[] PartyId { get; set; } = []; }
internal sealed class SalesCommitmentLineRow { public byte[] OrderId { get; set; } = []; public byte[] LineId { get; set; } = []; public byte[]? SourceLine { get; set; } public byte[] Product { get; set; } = []; public byte[] QuantityBits { get; set; } = []; public byte[] Uom { get; set; } = []; public byte[] PriceBits { get; set; } = []; public string Currency { get; set; } = ""; public int ProductKind { get; set; } }
internal sealed class SalesCheckpointCoverageRow { public byte[] OrderId { get; set; } = []; public byte[] Version { get; set; } = []; public byte[] SnapshotHash { get; set; } = []; }
internal sealed class SalesTerminationRow { public byte[] Id {get;set;}=[]; public byte[] Company {get;set;}=[]; public byte[] OrderId {get;set;}=[]; public long Sequence {get;set;} public byte[] LineId {get;set;}=[]; public byte[] Product {get;set;}=[]; public byte[] Uom {get;set;}=[]; public byte[] AmountBits {get;set;}=[]; public byte[] Actor {get;set;}=[]; public DateTimeOffset At {get;set;} public string Reason {get;set;}=""; public string SourceAction {get;set;}=""; public byte[] PreviousVersion {get;set;}=[]; public byte[] ResultVersion {get;set;}=[]; }
internal sealed class SalesFinalizationRow { public byte[] OrderId {get;set;}=[]; public byte[] Company {get;set;}=[]; public int State {get;set;} public byte[] Actor {get;set;}=[]; public DateTimeOffset At {get;set;} public string? Reason {get;set;} public byte[] PreviousVersion {get;set;}=[]; public byte[] ResultVersion {get;set;}=[]; }
internal sealed class CheckpointApprovalPolicyRow { public byte[] Company { get; set; } = []; public string Action { get; set; } = ""; public long Revision { get; set; } public int Requirement { get; set; } public byte[] Actor { get; set; } = []; public DateTimeOffset At { get; set; } }
internal sealed class CheckpointReservationPolicyRow { public byte[] Company { get; set; } = []; public long Revision { get; set; } public int Requirement { get; set; } public byte[] Actor { get; set; } = []; public DateTimeOffset At { get; set; } }

internal sealed class WorkflowRequestRow { public byte[] Company {get;set;}=[]; public string Operation {get;set;}=""; public byte[] KeyHash {get;set;}=[]; public byte[] KeyBytes {get;set;}=[]; public byte[] RequestBytes {get;set;}=[]; public byte[] Outcome {get;set;}=[]; public DateTimeOffset At {get;set;} }
internal sealed class WorkflowDecisionRow { public byte[] Id {get;set;}=[]; public byte[] Company {get;set;}=[]; public string Action {get;set;}=""; public byte[] Target {get;set;}=[]; public long Sequence {get;set;} public string? Prerequisite {get;set;} public byte[] Context {get;set;}=[]; public int Decision {get;set;} public byte[] Actor {get;set;}=[]; public DateTimeOffset At {get;set;} }
internal sealed class WorkflowRevocationRow { public byte[] DecisionId {get;set;}=[]; public byte[] Company {get;set;}=[]; public byte[] Actor {get;set;}=[]; public DateTimeOffset At {get;set;} }

internal sealed class ApprovalPolicyManifestRow { public byte[] Company {get;set;}=[]; public string Action {get;set;}=""; public long Revision {get;set;} public int ItemCount {get;set;} }
internal sealed class ApprovalPolicyItemRow { public byte[] Company {get;set;}=[]; public string Action {get;set;}=""; public long Revision {get;set;} public string Prerequisite {get;set;}=""; public int Kind {get;set;} }
