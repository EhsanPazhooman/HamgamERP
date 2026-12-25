using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Hamgam.Product.Persistence;

public sealed class ProductDbContext(DbContextOptions<ProductDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("product");
        var row = modelBuilder.Entity<ProductRow>();
        row.ToTable("Products", t => t.HasCheckConstraint("CK_Products_Kind", "[Kind] IN (1, 2)"));
        row.HasKey(x => x.Id);
        row.Property(x => x.DisplayName).HasMaxLength(200);
        row.Property(x => x.SalesUnitPriceBits).HasColumnType("binary(16)");
        row.Property(x => x.Uom).HasMaxLength(128);
        row.Property(x => x.Version).IsRowVersion();
        row.Property(x => x.Id).HasField("_id").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).ValueGeneratedNever();
        row.Property(x => x.CompanyKey).HasField("_companyKey").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).IsRequired();
        var comparer = new ValueComparer<byte[]>((a, b) => a != null && b != null && a.SequenceEqual(b), a => a.Aggregate(17, (h, b) => unchecked(h * 31 + b)), a => (byte[])a.Clone());
        row.Metadata.FindProperty(nameof(ProductRow.Id))!.SetValueComparer(comparer);
        row.Metadata.FindProperty(nameof(ProductRow.CompanyKey))!.SetValueComparer(comparer);
    }
    private void ValidateChanges()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries<ProductRow>().Any(x => x.State == EntityState.Added && x.Entity.Kind == Hamgam.Product.Domain.ProductKind.Good && (x.Entity.SalesUnitPriceBits is null || x.Entity.Uom is null)))
            throw new InvalidOperationException("New Goods require a configured sales unit price and unit of measure.");
        if (ChangeTracker.Entries<ProductRow>().Any(x => x.State == EntityState.Deleted || (x.State == EntityState.Modified && x.Properties.Any(p => p.IsModified && p.Metadata.Name != nameof(ProductRow.SalesUnitPriceBits) && p.Metadata.Name != nameof(ProductRow.Uom)))))
            throw new InvalidOperationException("Product identity, ownership and current representation cannot be changed through this candidate context.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { ValidateChanges(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default) { ValidateChanges(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct); }
}
