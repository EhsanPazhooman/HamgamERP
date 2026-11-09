using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Hamgam.Sales.Persistence;

public sealed class SalesDbContext(DbContextOptions<SalesDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("sales");
        var row = modelBuilder.Entity<CustomerOrderRow>();
        row.ToTable("CustomerOrders", t => t.HasCheckConstraint("CK_CustomerOrders_Open", "[State] = 0"));
        row.HasKey(x => x.Id);
        row.Property(x => x.Id).HasField("_id").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).ValueGeneratedNever();
        row.Property(x => x.CompanyKey).HasField("_companyKey").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).IsRequired();
        row.Property(x => x.RelationshipKey).HasField("_relationshipKey").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).IsRequired();
        row.Property(x => x.Number).HasField("_number").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(max)").IsRequired();
        var comparer = new ValueComparer<byte[]>((a, b) => a != null && b != null && a.SequenceEqual(b), a => a.Aggregate(17, (h, b) => unchecked(h * 31 + b)), a => (byte[])a.Clone());
        foreach (var name in new[] { nameof(CustomerOrderRow.Id), nameof(CustomerOrderRow.CompanyKey), nameof(CustomerOrderRow.RelationshipKey), nameof(CustomerOrderRow.Number) }) row.Metadata.FindProperty(name)!.SetValueComparer(comparer);
    }
    private void ValidateChanges()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries<CustomerOrderRow>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Customer Order candidate rows cannot be modified or deleted.");
        if (ChangeTracker.Entries<CustomerOrderRow>().Any(x => x.State == EntityState.Added))
            throw new InvalidOperationException("Customer Order writes are blocked until Business Number uniqueness is resolved.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { ValidateChanges(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default) { ValidateChanges(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct); }
}
