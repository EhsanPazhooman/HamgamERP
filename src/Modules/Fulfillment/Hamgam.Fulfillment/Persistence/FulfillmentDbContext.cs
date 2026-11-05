using Microsoft.EntityFrameworkCore;

namespace Hamgam.Fulfillment.Persistence;

public sealed class FulfillmentDbContext(DbContextOptions<FulfillmentDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("fulfillment");
    }
}
