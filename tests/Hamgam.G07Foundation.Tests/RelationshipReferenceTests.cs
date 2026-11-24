using Hamgam.ApiHost.G12;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

public class RelationshipReferenceTests
{
    private sealed record Context(ActorId Actor, CompanyId Company) : IEffectiveContext;
    private sealed class Access(string actor, string company) : IEffectiveContextAccessor
    { public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new(actor),new(company))); }
    private sealed class Store : ICustomerRelationshipStore
    {
        public int Reads;
        public ValueTask<CustomerRelationship?> FindByIdAsync(CompanyId c,CustomerRelationshipId i,CancellationToken ct)=>throw new NotSupportedException();
        public ValueTask<CustomerRelationship?> FindByPartyAsync(CompanyId c,PartyReference p,CancellationToken ct)=>throw new NotSupportedException();
        public ValueTask<CreateRelationshipStoreResult> TryCreateAsync(CustomerRelationship r,CancellationToken ct)=>throw new NotSupportedException();
        public ValueTask<IReadOnlyList<CustomerRelationship>> ListAsync(CompanyId c,CustomerRelationshipState? s,int n,CancellationToken ct) { Reads++; return ValueTask.FromResult<IReadOnlyList<CustomerRelationship>>([new(new("r"),new PartyReference.Person(new("p")),c)]); }
    }
    [Fact] public async Task Only_demo_company_and_actor_can_use_demo_binding()
    {
        var store=new Store();
        DefaultHttpContext Request(string actor,string company) => new() {RequestServices=new ServiceCollection().AddSingleton<IEffectiveContextAccessor>(new Access(actor,company)).AddSingleton<ICustomerRelationshipStore>(store).AddSingleton<DevelopmentDemoRelationshipReadAuthorizer>().BuildServiceProvider()};
        Assert.Equal(403,((IStatusCodeHttpResult)await G12RelationshipReferences.ReadAsync(Request("other","HAMGAM-DEMO"),25,default)).StatusCode);
        Assert.Equal(403,((IStatusCodeHttpResult)await G12RelationshipReferences.ReadAsync(Request("DEMO-ACTOR","other"),25,default)).StatusCode);
        Assert.Equal(0,store.Reads);
        Assert.Equal(200,((IStatusCodeHttpResult)await G12RelationshipReferences.ReadAsync(Request("DEMO-ACTOR","HAMGAM-DEMO"),25,default)).StatusCode);
        Assert.Equal(400,((IStatusCodeHttpResult)await G12RelationshipReferences.ReadAsync(Request("DEMO-ACTOR","HAMGAM-DEMO"),100,default)).StatusCode);
        Assert.Equal(1,store.Reads);
    }
}
