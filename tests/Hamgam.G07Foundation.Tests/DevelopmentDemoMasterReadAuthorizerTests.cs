using Hamgam.ApiHost.G12;
using Hamgam.Application.Foundation;
using Hamgam.Foundation.Contracts;
using Xunit;

public class DevelopmentDemoMasterReadAuthorizerTests
{
    [Fact]
    public async Task Grants_only_demo_actor_company_and_read_operations()
    {
        var authorizer = new DevelopmentDemoMasterReadAuthorizer();
        var demo = new TrustedIdentity(new ActorId("DEMO-ACTOR"), new CompanyId("HAMGAM-DEMO"));
        Assert.True(await authorizer.IsAllowedAsync(demo, MasterOperation.ReadProduct, default));
        Assert.True(await authorizer.IsAllowedAsync(demo, MasterOperation.ReadWarehouse, default));
        Assert.False(await authorizer.IsAllowedAsync(demo, MasterOperation.CreateProduct, default));
        Assert.False(await authorizer.IsAllowedAsync(demo, MasterOperation.CreateWarehouse, default));
        Assert.False(await authorizer.IsAllowedAsync(new TrustedIdentity(new ActorId("OTHER"), demo.Company), MasterOperation.ReadProduct, default));
        Assert.False(await authorizer.IsAllowedAsync(new TrustedIdentity(demo.Actor, new CompanyId("OTHER")), MasterOperation.ReadWarehouse, default));
    }
}
