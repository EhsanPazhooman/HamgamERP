using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Hamgam.Sales.Persistence;

// Offline migration generation only: never a real target.
public sealed class SalesOrderPersistenceDesignTimeFactory : IDesignTimeDbContextFactory<SalesOrderPersistenceContext>
{
    public SalesOrderPersistenceContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<SalesOrderPersistenceContext>()
        .UseSqlServer("Server=design-time.invalid;Database=not-a-target;Integrated Security=true;TrustServerCertificate=true",
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "sales")).Options);
}
