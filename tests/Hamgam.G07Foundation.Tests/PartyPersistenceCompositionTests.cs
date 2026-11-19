using Hamgam.Application.Party;
using Hamgam.Party.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public sealed class PartyPersistenceCompositionTests
{
    [Fact]
    public void Missing_authoritative_dependencies_fail_before_registering_a_writer()
    {
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => services.AddPartyRelationshipServices());
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(ICustomerRelationshipStore));
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(PartyApplicationService));
    }
}
