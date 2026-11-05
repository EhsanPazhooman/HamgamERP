using Microsoft.EntityFrameworkCore;

namespace Hamgam.Party.Persistence;

public sealed class PartyDbContext(DbContextOptions<PartyDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema("party");
    }
}
