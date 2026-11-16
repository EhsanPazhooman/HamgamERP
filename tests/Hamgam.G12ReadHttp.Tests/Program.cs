using System.Net;
using System.Reflection;
using Hamgam.ApiHost.G12;
using Hamgam.Application.Sales;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using System.Text.Json.Serialization;

if (args.Length == 1 && args[0] == "--verify-disabled")
{
    var manager=new ApplicationPartManager(); manager.ApplicationParts.Add(new AssemblyPart(typeof(CustomerOrderReadController).Assembly)); manager.FeatureProviders.Add(new ControllerFeatureProvider());
    var feature=new ControllerFeature(); manager.PopulateFeature(feature);
    if (feature.Controllers.Any(c=>c.AsType()==typeof(CustomerOrderReadController) || c.AsType()==typeof(SalesOrderReadController))) Environment.ExitCode=1;
    return;
}
if (args.Length == 1 && args[0] == "--verify-cancellation")
{
    using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
    var owner = new TestOwner("valid"); var reads = new G12OrderReads(owner,owner,owner,owner);
    try { await reads.CustomerAsync("co",cancellation.Token); Environment.ExitCode=1; } catch (OperationCanceledException) { }
    try { await reads.SalesAsync("so",cancellation.Token); Environment.ExitCode=1; } catch (OperationCanceledException) { }
    return;
}
if (args.Length != 1 || args[0] != "--isolated-read-tests") return;
var builder=WebApplication.CreateBuilder(Array.Empty<string>());
builder.Configuration.Sources.Clear();
builder.WebHost.ConfigureKestrel(x=>x.Listen(IPAddress.Loopback,0));
builder.Services.AddControllers().ConfigureApplicationPartManager(x=>x.FeatureProviders.Add(new ExplicitControllers())).AddJsonOptions(x=>x.JsonSerializerOptions.DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull);
var mode=Environment.GetEnvironmentVariable("G12_READ_TEST_MODE") ?? "valid";
builder.Services.AddSingleton(new TestOwner(mode));
if (mode != "missing-identity") builder.Services.AddSingleton<IG12TrustedIdentityProvider>(s=>s.GetRequiredService<TestOwner>());
if (mode != "missing-authorizer") builder.Services.AddSingleton<IG12ReadAuthorizer>(s=>s.GetRequiredService<TestOwner>());
if (mode != "missing-reader") { builder.Services.AddSingleton<IVersionedCustomerOrderReader>(s=>s.GetRequiredService<TestOwner>()); builder.Services.AddSingleton<ISalesOrderReader>(s=>s.GetRequiredService<TestOwner>()); }
builder.Services.AddScoped(s=>new G12OrderReads(s.GetService<IG12TrustedIdentityProvider>(),s.GetService<IG12ReadAuthorizer>(),s.GetService<IVersionedCustomerOrderReader>(),s.GetService<ISalesOrderReader>()));
var app=builder.Build(); app.MapControllers(); await app.StartAsync();
Console.WriteLine("READ_TEST_URL="+app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
await app.WaitForShutdownAsync();

sealed class ExplicitControllers : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) { feature.Controllers.Add(typeof(CustomerOrderReadController).GetTypeInfo()); feature.Controllers.Add(typeof(SalesOrderReadController).GetTypeInfo()); }
}
sealed class TestOwner(string mode) : IG12TrustedIdentityProvider, IG12ReadAuthorizer, IVersionedCustomerOrderReader, ISalesOrderReader
{
    private readonly CompanyId company=new("company-a");
    public ValueTask<IdentityResolution> ResolveAsync(CancellationToken ct) { ct.ThrowIfCancellationRequested(); if(mode=="identity-throw") throw new InvalidOperationException("private identity details"); return ValueTask.FromResult(mode switch {
        "invalid-identity" => new IdentityResolution(IdentityStatus.Unauthenticated),
        "identity-unavailable" => new IdentityResolution(IdentityStatus.Unavailable),
        _ => new IdentityResolution(IdentityStatus.Authenticated,new(new("actor"),company)) }); }
    public ValueTask<bool> CanReadAsync(TrustedIdentity c, G12ReadResource r, CancellationToken ct) => mode=="authorizer-throw" ? throw new InvalidOperationException("private authorization details") : ValueTask.FromResult(mode != "denied");
    private CustomerOrder Order() => new CustomerOrder(new(mode=="wrong-id" ? "other-co" : "co"),mode=="foreign" ? new("company-b") : company,new("relationship"),new("CO-1")).AddLine(new(new("line"),new("good"),new(2,new("kg"))));
    public ValueTask<VersionedCustomerOrder?> FindAsync(CompanyId c, CustomerOrderId id, CancellationToken ct)
    {
        if (mode=="throw") throw new InvalidOperationException("private provider details");
        return ValueTask.FromResult<VersionedCustomerOrder?>(id.Value=="co" ? new(Order(),new(mode=="bad-version" ? "" : "co-version")) : null);
    }
    public ValueTask<VersionedSalesOrder?> FindAsync(CompanyId c, SalesOrderId id, CancellationToken ct)
    {
        if (mode=="throw") throw new InvalidOperationException("private provider details");
        if (id.Value!="so") return ValueTask.FromResult<VersionedSalesOrder?>(null);
        var source=Order().Accept(new("actor"),DateTimeOffset.UnixEpoch);
        var order=SalesOrderDraft.Derive(new(mode=="wrong-id" ? "other-so" : "so"),source.Company,new("SO-1"),source,new Dictionary<CustomerOrderLineId,SalesOrderLineId>{{new("line"),new("sales-line")}});
        return ValueTask.FromResult<VersionedSalesOrder?>(new(order,new(mode=="bad-version" ? "" : "so-version")));
    }
}
