using Hamgam.ApiHost.G12;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Domain;
using Xunit;

public class CustomerNumberLookupTests
{
    sealed class Owner : ICustomerOrderReader, IVersionedCustomerOrderReader, IG12TrustedIdentityProvider, IG12ReadAuthorizer
    {
        public CustomerOrder? Order = new(new("id"), new("company"), new("relationship"), new("CO-000001"));
        public bool Allow = true;
        public int Calls;
        public ValueTask<IdentityResolution> ResolveAsync(CancellationToken ct) => ValueTask.FromResult(new IdentityResolution(IdentityStatus.Authenticated, new TrustedIdentity(new("actor"), new("company"))));
        public ValueTask<bool> CanReadAsync(TrustedIdentity identity, G12ReadResource resource, CancellationToken ct) => ValueTask.FromResult(Allow);
        public ValueTask<CustomerOrder?> FindByNumberAsync(CompanyId company, CustomerOrderBusinessNumber number, CancellationToken ct) { Calls++; Assert.Equal("company",company.Value); return ValueTask.FromResult(Order); }
        public ValueTask<CustomerOrder?> FindByIdAsync(CompanyId company, CustomerOrderId id, CancellationToken ct) => ValueTask.FromResult(Order);
        public ValueTask<IReadOnlyList<CustomerOrder>> ListAsync(CompanyId company, CustomerOrderId? after, int limit, CancellationToken ct) => throw new NotSupportedException();
        public ValueTask<VersionedCustomerOrder?> FindAsync(CompanyId company, CustomerOrderId id, CancellationToken ct) => ValueTask.FromResult(Order is null ? null : new VersionedCustomerOrder(Order, new("v1")));
    }
    static Task<G12OrderReads.Outcome> Read(Owner owner, string number) => G12CustomerNumberLookup.ReadAsync(number,owner,owner,owner,new G12OrderReads(owner,owner,owner,null),CancellationToken.None);

    [Fact] public async Task Checks_authorization_before_owner_access() { var o=new Owner {Allow=false}; Assert.Equal(403,(await Read(o,"CO-000001")).Status); Assert.Equal(0,o.Calls); Assert.Equal(503,(await G12CustomerNumberLookup.ReadAsync("CO-000001",null,o,o,new G12OrderReads(o,o,o,null),CancellationToken.None)).Status); }
    [Fact] public async Task Reads_only_matching_company_and_number() { var o=new Owner(); Assert.Equal(200,(await Read(o,"CO-000001")).Status); Assert.Equal(200,(await Read(o,"CO-۰۰۰۰۰۱")).Status); Assert.Equal(404,(await Read(o,"CO-000002")).Status); o.Order=new(new("id"),new("other"),new("relationship"),new("CO-000001")); Assert.Equal(404,(await Read(o,"CO-000001")).Status); o.Order=null; Assert.Equal(404,(await Read(o,"CO-000001")).Status); }
}
