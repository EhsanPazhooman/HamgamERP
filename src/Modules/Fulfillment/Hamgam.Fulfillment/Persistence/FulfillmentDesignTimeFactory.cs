using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Hamgam.Fulfillment.Persistence;

// Used only to construct the model for offline migration tooling.
public sealed class FulfillmentDesignTimeFactory : IDesignTimeDbContextFactory<FulfillmentDbContext>
{
    public FulfillmentDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<FulfillmentDbContext>()
        .UseSqlServer("Server=design-time.invalid;Database=not-a-target;Integrated Security=true;TrustServerCertificate=true",
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "fulfillment")).Options);
}
