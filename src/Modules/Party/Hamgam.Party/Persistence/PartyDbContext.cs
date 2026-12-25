using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Domain;

namespace Hamgam.Party.Persistence;

public sealed class PartyDbContext(DbContextOptions<PartyDbContext> options) : DbContext(options)
{
    // A single SaveChanges commits the state and new fact together. Caller must
    // establish scope/authorization and set the original concurrency token.
    public void RecordTransition(RelationshipRow row, CustomerRelationshipState next, ActorId actor, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(row); ArgumentNullException.ThrowIfNull(actor);
        if (Entry(row).State != EntityState.Unchanged) throw new InvalidOperationException("A tracked unchanged relationship is required.");
        if (!((row.State == CustomerRelationshipState.Active && next == CustomerRelationshipState.Inactive) ||
              (row.State == CustomerRelationshipState.Inactive && next == CustomerRelationshipState.Active)))
            throw new InvalidOperationException("Invalid relationship transition.");
        row.ChangeState(next);
        Add(new LifecycleRow(row.Id, next, actor, at));
    }
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("party");
        var relationship = modelBuilder.Entity<RelationshipRow>();
        relationship.Property(x => x.DisplayName).HasMaxLength(200);
        relationship.Property(x => x.CustomerCode).HasMaxLength(128).UseCollation("Latin1_General_100_CI_AS_SC").IsRequired();
        relationship.HasIndex(x => new { x.CompanyKey, x.CustomerCode }).IsUnique();
        relationship.Property(x => x.Phone).HasMaxLength(50);
        relationship.Property(x => x.Address).HasMaxLength(2000);
        relationship.Property(x => x.NationalIdentifier).HasMaxLength(11);
        relationship.ToTable("CustomerRelationships");
        relationship.HasKey(x => x.Id);
        relationship.Property(x => x.Id).HasField("_id").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).ValueGeneratedNever();
        relationship.Property(x => x.CompanyKey).HasField("_companyKey").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).IsRequired();
        relationship.Property(x => x.PartyKey).HasField("_partyKey").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).IsRequired();
        relationship.Property(x => x.Version).HasField("_version").UsePropertyAccessMode(PropertyAccessMode.Field).IsRowVersion();
        relationship.HasIndex(x => new { x.CompanyKey, x.PartyKind, x.PartyKey }).IsUnique();
        relationship.ToTable(t => { t.HasCheckConstraint("CK_Relationship_Kind", "[PartyKind] IN (1, 2)"); t.HasCheckConstraint("CK_Relationship_State", "[State] IN (0, 1)"); });
        var fact = modelBuilder.Entity<LifecycleRow>();
        fact.ToTable("CustomerRelationshipHistory");
        fact.HasKey(x => x.Id);
        fact.Property(x => x.RelationshipId).HasField("_relationshipId").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).IsRequired();
        fact.Property(x => x.Actor).IsRequired();
        fact.HasOne<RelationshipRow>().WithMany().HasForeignKey(x => x.RelationshipId).OnDelete(DeleteBehavior.Restrict);
        // Full scope/request/outcome values: no hash-only uniqueness and no retention policy.
        var outcome = modelBuilder.Entity<LifecycleOutcomeRow>();
        outcome.ToTable("LifecycleCommandOutcomes");
        outcome.HasKey(x => x.Id);
        outcome.Property(x => x.Scope).HasField("_scope").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(max)").IsRequired();
        outcome.Property(x => x.Request).HasField("_request").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(max)").IsRequired();
        outcome.Property(x => x.Outcome).HasField("_outcome").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(max)").IsRequired();
        outcome.Property(x => x.Actor).IsRequired();
        var binaryComparer = new ValueComparer<byte[]>(
            (left, right) => left != null && right != null && left.SequenceEqual(right),
            value => value.Aggregate(17, (hash, b) => unchecked(hash * 31 + b)),
            value => (byte[])value.Clone());
        foreach (var property in new[] { relationship.Metadata.FindProperty(nameof(RelationshipRow.Id)), relationship.Metadata.FindProperty(nameof(RelationshipRow.CompanyKey)), relationship.Metadata.FindProperty(nameof(RelationshipRow.PartyKey)), relationship.Metadata.FindProperty(nameof(RelationshipRow.Version)), fact.Metadata.FindProperty(nameof(LifecycleRow.RelationshipId)), outcome.Metadata.FindProperty(nameof(LifecycleOutcomeRow.Scope)), outcome.Metadata.FindProperty(nameof(LifecycleOutcomeRow.Request)), outcome.Metadata.FindProperty(nameof(LifecycleOutcomeRow.Outcome)) })
            property!.SetValueComparer(binaryComparer);
    }

    private void ValidateChanges()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries<LifecycleOutcomeRow>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Completed command outcomes are immutable.");
        if (ChangeTracker.Entries<LifecycleRow>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Lifecycle history is append-only.");
        if (ChangeTracker.Entries<RelationshipRow>().Any(x => x.State == EntityState.Deleted))
            throw new InvalidOperationException("Relationship identity must be retained.");
        foreach (EntityEntry<RelationshipRow> entry in ChangeTracker.Entries<RelationshipRow>().Where(x => x.State == EntityState.Modified))
            if (entry.Property(x => x.Id).IsModified || entry.Property(x => x.CompanyKey).IsModified || entry.Property(x => x.PartyKey).IsModified || entry.Property(x => x.PartyKind).IsModified)
                throw new InvalidOperationException("Relationship participants are immutable.");
        foreach (var entry in ChangeTracker.Entries<RelationshipRow>().Where(x => x.State == EntityState.Modified && x.Property(y => y.State).IsModified))
        {
            var previous = entry.Property(x => x.State).OriginalValue;
            var next = entry.Entity.State;
            if (!((previous == CustomerRelationshipState.Active && next == CustomerRelationshipState.Inactive) ||
                  (previous == CustomerRelationshipState.Inactive && next == CustomerRelationshipState.Active)))
                throw new InvalidOperationException("Invalid relationship transition.");
            var matching = ChangeTracker.Entries<LifecycleRow>().Count(x => x.State == EntityState.Added && x.Entity.State == next && x.Entity.RelationshipId.SequenceEqual(entry.Entity.Id));
            if (matching != 1) throw new InvalidOperationException("A transition requires exactly one lifecycle fact.");
        }
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { ValidateChanges(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    { ValidateChanges(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken); }
}
