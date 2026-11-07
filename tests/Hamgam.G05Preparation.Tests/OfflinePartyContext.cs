using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Hamgam.Party.Persistence;

namespace Hamgam.G05Preparation.Tests;

internal sealed class NoConnectionInterceptor : DbConnectionInterceptor
{
    public override InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) => throw new InvalidOperationException("Provider-free test prohibited a database connection.");
    public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) => throw new InvalidOperationException("Provider-free test prohibited a database connection.");
}
internal static class OfflinePartyContext
{
    public static DbContextOptions<PartyDbContext> Options() => new DbContextOptionsBuilder<PartyDbContext>().UseSqlServer("Server=unused;Database=unused").AddInterceptors(new NoConnectionInterceptor()).Options;
    public static PartyDbContext Create() => new(Options());
}
