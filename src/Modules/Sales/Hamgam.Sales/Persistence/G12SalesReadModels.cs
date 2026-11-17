using System;
using System.Collections.Generic;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hamgam.Sales.Persistence;

// Inactive read representation. No migrations, writer, version generation or registration.
// String equality, database collation and physical uniqueness require separate approval.
public sealed class G12CustomerRow
{
    public string Company { get; set; } = ""; public string Id { get; set; } = ""; public string Number { get; set; } = "";
    public string Relationship { get; set; } = ""; public string Version { get; set; } = ""; public CustomerOrderState State { get; set; }
    public string? DecisionActor { get; set; } public DateTimeOffset? DecisionAt { get; set; } public string? RejectionReason { get; set; }
    public List<G12CustomerLineRow> Lines { get; set; } = new();
}
public sealed class G12CustomerLineRow
{
    public string Company { get; set; } = ""; public string OrderId { get; set; } = ""; public string Id { get; set; } = "";
    public int Position { get; set; } public string Product { get; set; } = ""; public decimal Amount { get; set; } public string Uom { get; set; } = "";
}
public sealed class G12SalesRow
{
    public string Company { get; set; } = ""; public string Id { get; set; } = ""; public string Number { get; set; } = "";
    public string Version { get; set; } = ""; public string SourceOrder { get; set; } = ""; public string Relationship { get; set; } = "";
    public string? CommitActor { get; set; } public DateTimeOffset? CommitAt { get; set; } public CommittedPartyKind? PartyKind { get; set; } public string? PartyId { get; set; }
    public List<G12SalesLineRow> Lines { get; set; } = new();
}
public sealed class G12SalesLineRow
{
    public string Company { get; set; } = ""; public string OrderId { get; set; } = ""; public string Id { get; set; } = ""; public int Position { get; set; }
    public string SourceLine { get; set; } = ""; public string Product { get; set; } = ""; public decimal Amount { get; set; } public string Uom { get; set; } = "";
    public decimal? Price { get; set; } public string? Currency { get; set; }
    // Committed facts are separate from draft material; no current master substitutions.
    public string? CommittedSourceLine { get; set; } public string? CommittedProduct { get; set; } public decimal? CommittedAmount { get; set; }
    public string? CommittedUom { get; set; } public decimal? CommittedPrice { get; set; } public string? CommittedCurrency { get; set; } public CommittedProductKind? ProductKind { get; set; }
}
public sealed class G12SalesReadContext(DbContextOptions<G12SalesReadContext> options) : DbContext(options)
{
    public DbSet<G12CustomerRow> Customers => Set<G12CustomerRow>(); public DbSet<G12SalesRow> Orders => Set<G12SalesRow>();
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasDefaultSchema("sales");
        b.Entity<G12CustomerRow>().ToTable("G12CustomerOrderRead").HasKey(x => new { x.Company, x.Id });
        b.Entity<G12CustomerLineRow>().ToTable("G12CustomerOrderLineRead").HasKey(x => new { x.Company, x.OrderId, x.Id });
        b.Entity<G12CustomerRow>().HasMany(x => x.Lines).WithOne().HasForeignKey(x => new { x.Company, x.OrderId });
        b.Entity<G12SalesRow>().ToTable("G12SalesOrderRead").HasKey(x => new { x.Company, x.Id });
        b.Entity<G12SalesLineRow>().ToTable("G12SalesOrderLineRead").HasKey(x => new { x.Company, x.OrderId, x.Id });
        b.Entity<G12SalesRow>().HasMany(x => x.Lines).WithOne().HasForeignKey(x => new { x.Company, x.OrderId });
    }
    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw new InvalidOperationException("Read-only model.");
    public override System.Threading.Tasks.Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, System.Threading.CancellationToken ct = default) => throw new InvalidOperationException("Read-only model.");
}
