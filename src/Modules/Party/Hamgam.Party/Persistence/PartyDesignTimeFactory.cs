using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Hamgam.Party.Persistence;

// Model scaffolding only: constructing the context does not open a connection.
// This placeholder is not an authorized database target or a runtime provider.
public sealed class PartyDesignTimeFactory : IDesignTimeDbContextFactory<PartyDbContext>
{
    public PartyDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PartyDbContext>()
            .UseSqlServer("Server=design-time.invalid;Database=not-a-target;Integrated Security=true;TrustServerCertificate=true",
                sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "party"))
            .Options;
        return new PartyDbContext(options);
    }
}
