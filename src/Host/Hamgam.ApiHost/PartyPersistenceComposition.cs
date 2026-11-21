using Hamgam.Application.Party;
using Hamgam.Party.Contracts;
using Hamgam.Party.Persistence;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;

public sealed class PartyLifecycleDbFactory(DbContextOptions<PartyDbContext> options) : IDbContextFactory<PartyDbContext>
{
    public PartyDbContext CreateDbContext()=>new(options);
}

// Explicit composition only; production startup must not call this without
// approved, authoritative security and Party-reference providers.
public static class PartyPersistenceComposition
{
    public static IServiceCollection AddPartyRelationshipServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var required = new[] { typeof(PartyDbContext), typeof(IEffectiveContextAccessor), typeof(IPartyOperationAuthorizer),
            typeof(IPartyReferenceReader), typeof(ICustomerRelationshipIdGenerator) };
        if (required.Any(type => !services.Any(descriptor => descriptor.ServiceType == type)))
            throw new InvalidOperationException("Trusted context, authorization, Party reference and identity providers are required.");
        services.TryAddScoped<ICustomerRelationshipStore, EfCustomerRelationshipStore>();
        services.TryAddScoped<PartyApplicationService>();
        return services;
    }
}
