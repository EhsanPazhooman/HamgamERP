using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hamgam.Product.Contracts;

namespace Hamgam.Product.Persistence;

public sealed class ProductDbContext(DbContextOptions<ProductDbContext> options) : DbContext(options)
{
    internal const string ProductCodeIndex = "IX_Products_CompanyKey_Code";

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("product");
        var row = modelBuilder.Entity<ProductRow>();
        row.ToTable("Products", t => t.HasCheckConstraint("CK_Products_Kind", "[Kind] IN (1, 2)"));
        row.HasKey(x => x.Id);
        row.Property(x => x.Code).HasMaxLength(Domain.Product.CodeLimit).UseCollation("Latin1_General_100_CI_AS_SC").IsRequired();
        row.HasIndex(x => new { x.CompanyKey, x.Code }).IsUnique().HasDatabaseName(ProductCodeIndex);
        row.Property(x => x.DisplayName).HasMaxLength(Domain.Product.DisplayNameLimit);
        row.Property(x => x.SalesUnitPriceBits).HasColumnType("binary(16)");
        row.Property(x => x.Uom).HasMaxLength(128);
        row.Property(x => x.Version).IsRowVersion();
        row.Property(x => x.Id).HasField("_id").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).ValueGeneratedNever();
        row.Property(x => x.CompanyKey).HasField("_companyKey").UsePropertyAccessMode(PropertyAccessMode.Field).HasColumnType("varbinary(258)").HasMaxLength(258).IsRequired();
        var comparer = new ValueComparer<byte[]>((a, b) => a != null && b != null && a.SequenceEqual(b), a => a.Aggregate(17, (h, b) => unchecked(h * 31 + b)), a => (byte[])a.Clone());
        row.Metadata.FindProperty(nameof(ProductRow.Id))!.SetValueComparer(comparer);
        row.Metadata.FindProperty(nameof(ProductRow.CompanyKey))!.SetValueComparer(comparer);

        var bundle = modelBuilder.Entity<ProductBundleRow>();
        bundle.ToTable("ProductBundles");
        bundle.HasKey(x => x.Id);
        bundle.Property(x => x.Id).ValueGeneratedNever();
        bundle.Property(x => x.CompanyKey).HasMaxLength(258).IsRequired();
        bundle.Property(x => x.Code).HasMaxLength(BundleDefinition.CodeLimit).UseCollation("Latin1_General_100_CI_AS");
        bundle.Property(x => x.Name).HasMaxLength(BundleDefinition.NameLimit).UseCollation("Latin1_General_100_CI_AS");
        bundle.Property(x => x.Description).HasMaxLength(BundleDefinition.DescriptionLimit);
        bundle.Property(x => x.Version).IsRowVersion();
        bundle.HasIndex(x => new { x.CompanyKey, x.Code }).IsUnique();
        var component = modelBuilder.Entity<ProductBundleComponentRow>();
        component.ToTable("ProductBundleComponents");
        component.HasKey(x => new { x.BundleId, x.Position });
        component.Property(x => x.ProductId).HasMaxLength(258).IsRequired();
        component.Property(x => x.QuantityBits).HasColumnType("binary(16)").IsRequired();
        component.Ignore(x => x.Quantity);
        bundle.HasMany(x => x.Components).WithOne().HasForeignKey(x => x.BundleId);
        component.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);

        var formulaSet = modelBuilder.Entity<FormulaSetRow>();
        formulaSet.ToTable("FormulaSets", t => t.HasCheckConstraint("CK_FormulaSets_DefinitionJson", "ISJSON([DefinitionJson]) = 1"));
        formulaSet.HasKey(x => x.Id);
        formulaSet.Property(x => x.Id).ValueGeneratedNever();
        formulaSet.Property(x => x.CompanyKey).HasMaxLength(258).IsRequired();
        formulaSet.Property(x => x.Code).HasMaxLength(FormulaSetDefinition.CodeLimit).UseCollation("Latin1_General_100_CI_AS");
        formulaSet.Property(x => x.Name).HasMaxLength(FormulaSetDefinition.NameLimit).UseCollation("Latin1_General_100_CI_AS");
        formulaSet.Property(x => x.Description).HasMaxLength(FormulaSetDefinition.DescriptionLimit);
        formulaSet.Property(x => x.Version).IsRowVersion();
        formulaSet.HasIndex(x => new { x.CompanyKey, x.Code }).IsUnique();
    }
    private void ValidateChanges()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries<ProductRow>().Any(x => x.State == EntityState.Added && x.Entity.Kind == Hamgam.Product.Domain.ProductKind.Good && (x.Entity.SalesUnitPriceBits is null || x.Entity.Uom is null)))
            throw new InvalidOperationException("New Goods require a configured sales unit price and unit of measure.");
        if (ChangeTracker.Entries<ProductRow>().Any(x => x.State == EntityState.Deleted || (x.State == EntityState.Modified && x.Properties.Any(p =>
            p.IsModified && p.Metadata.Name is not (nameof(ProductRow.Code) or nameof(ProductRow.DisplayName) or nameof(ProductRow.SalesUnitPriceBits) or nameof(ProductRow.Uom))))))
            throw new InvalidOperationException("Product identity, ownership and current representation cannot be changed through this candidate context.");
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) { ValidateChanges(); return base.SaveChanges(acceptAllChangesOnSuccess); }
    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default) { ValidateChanges(); return base.SaveChangesAsync(acceptAllChangesOnSuccess, ct); }
}
