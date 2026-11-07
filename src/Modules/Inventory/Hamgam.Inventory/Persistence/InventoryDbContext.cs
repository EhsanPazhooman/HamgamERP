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
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("inventory");
        var row = modelBuilder.Entity<WarehouseRow>();
        row.ToTable("Warehouses");
        row.HasKey(x => x.Id);
        row.Property(x => x.Id).HasField("_id").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).ValueGeneratedNever();
        row.Property(x => x.CompanyKey).HasField("_companyKey").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).IsRequired();
        var comparer = new ValueComparer<byte[]>((a, b) => a != null && b != null && a.SequenceEqual(b), a => a.Aggregate(17, (h, b) => unchecked(h * 31 + b)), a => (byte[])a.Clone());
        row.Metadata.FindProperty(nameof(WarehouseRow.Id))!.SetValueComparer(comparer);
        row.Metadata.FindProperty(nameof(WarehouseRow.CompanyKey))!.SetValueComparer(comparer);
    }
    private void ValidateChanges()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries<WarehouseRow>().Any(x => x.State is EntityState.Modified or EntityState.Deleted))
            throw new InvalidOperationException("Warehouse identity and ownership cannot be changed through this candidate context.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { ValidateChanges(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default) { ValidateChanges(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct); }
}
