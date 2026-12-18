using System.Text.Json;
using Hamgam.ApiHost.G12;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Foundation.Contracts;
using Hamgam.Party.Contracts;
using Hamgam.Party.Domain;
using Hamgam.Party.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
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
        public ValueTask<IReadOnlyList<CustomerRelationship>> PageActiveAsync(CompanyId company,string name,CustomerRelationshipId? after,int limit,CancellationToken ct)
        {
            Reads++;
            Assert.Equal("HAMGAM-DEMO",company.Value);
            Assert.Equal("شرکت",name);
            Assert.Equal(2,limit);
            var next=new CustomerRelationship(new("r27"),new PartyReference.Company(new("p27")),company,"شرکت دوم");
            if(after is null)return ValueTask.FromResult<IReadOnlyList<CustomerRelationship>>([new(new("r26"),new PartyReference.Company(new("p26")),company,"شرکت اول"),next]);
            Assert.Equal("r26",after.Value);
            return ValueTask.FromResult<IReadOnlyList<CustomerRelationship>>([next]);
        }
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

    [Fact] public async Task Relationship_name_query_passes_filter_and_exclusive_cursor_to_the_owner()
    {
        var ct=TestContext.Current.CancellationToken;
        var store=new Store();
        using var services=new ServiceCollection().AddSingleton<IEffectiveContextAccessor>(new Access("DEMO-ACTOR","HAMGAM-DEMO"))
            .AddSingleton<ICustomerRelationshipStore>(store).AddSingleton<DevelopmentDemoRelationshipReadAuthorizer>().BuildServiceProvider();
        var http=new DefaultHttpContext{RequestServices=services};
        var first=await G12RelationshipReferences.ReadAsync(http,1,ct,"شرکت");
        using var page=JsonDocument.Parse(JsonSerializer.Serialize(((IValueHttpResult)first).Value));
        Assert.Equal("شرکت اول",page.RootElement.GetProperty("items")[0].GetProperty("displayName").GetString());
        Assert.True(page.RootElement.GetProperty("hasMore").GetBoolean());
        var cursor=page.RootElement.GetProperty("nextCursor").GetString();
        var next=await G12RelationshipReferences.ReadAsync(http,1,ct,"شرکت",cursor);
        using var nextPage=JsonDocument.Parse(JsonSerializer.Serialize(((IValueHttpResult)next).Value));
        Assert.Equal("شرکت دوم",nextPage.RootElement.GetProperty("items")[0].GetProperty("displayName").GetString());
        Assert.Equal(JsonValueKind.Null,nextPage.RootElement.GetProperty("nextCursor").ValueKind);
        var invalid=await G12RelationshipReferences.ReadAsync(http,1,ct,"شرکت","not-a-cursor");
        Assert.Equal(400,((IStatusCodeHttpResult)invalid).StatusCode);
        Assert.Equal(2,store.Reads);
    }

    [Fact] public void Relationship_search_bounds_the_active_owner_page_before_joining_history()
    {
        using var db=new PartyDbContext(new DbContextOptionsBuilder<PartyDbContext>().UseSqlServer("Server=unused;Database=unused").Options);
        var owner=new EfCustomerRelationshipStore(db);
        var sql=owner.WithHistory(owner.ActivePageQuery(new("company"),"شرکت",new("r25"),26)).ToQueryString();
        Assert.Contains("SELECT TOP (",sql);
        Assert.Contains("WHERE [CompanyKey] = @",sql);
        Assert.Contains("AND [State] = @",sql);
        Assert.Contains("CHARINDEX(@",sql);
        Assert.Contains("SUBSTRING([Id], 3, 256) > @",sql);
        Assert.Contains("LEFT JOIN [party].[CustomerRelationshipHistory]",sql);
    }
}
