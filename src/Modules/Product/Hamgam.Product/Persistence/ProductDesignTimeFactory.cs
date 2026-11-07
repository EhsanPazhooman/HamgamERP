using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Hamgam.Product.Persistence;

// Offline model scaffolding only; this placeholder is not a database target.
public sealed class ProductDesignTimeFactory : IDesignTimeDbContextFactory<ProductDbContext>
{
    public ProductDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<ProductDbContext>()
        .UseSqlServer("Server=design-time.invalid;Database=not-a-target;Integrated Security=true;TrustServerCertificate=true",
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "product")).Options);
}
