using System.Net;
using System.Reflection;
using Hamgam.ApiHost.G12;
using Hamgam.Application.Sales;
using Hamgam.Application.Fulfillment;
using Hamgam.Application.Party;
using Hamgam.Application.Security;
using Hamgam.Fulfillment.Domain;
using Hamgam.Fulfillment.Persistence;
using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Contracts;
using Hamgam.Sales.Persistence;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Serialization;
using System.Text.Json;
using System.Security.Claims;
using Hamgam.ApiHost.G12.SecurityPersistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

if (args.Length == 1 && args[0] == "--verify-disabled")
{
    var manager=new ApplicationPartManager(); manager.ApplicationParts.Add(new AssemblyPart(typeof(CustomerOrderReadController).Assembly)); manager.FeatureProviders.Add(new ControllerFeatureProvider());
    var feature=new ControllerFeature(); manager.PopulateFeature(feature);
    if (feature.Controllers.Any(c=>c.AsType()==typeof(CustomerOrderReadController) || c.AsType()==typeof(SalesOrderReadController) || c.AsType()==typeof(DeliveryDocumentReadController) || c.AsType()==typeof(G12CheckpointCommands))) Environment.ExitCode=1;
    return;
}
if (args.Length == 1 && args[0] == "--verify-command-guard")
{
    using var provider=new ServiceCollection().BuildServiceProvider();
    var commands=new G12CheckpointCommands(provider); var ct=CancellationToken.None;
    var versioned=new VersionedCommand("v","key"); var line=new CheckpointLine("line","source","1","kg");
    var results=new[] { await commands.Create(new("relationship","key",[line]),ct),await commands.RecoverCreate(new("relationship","key",[line]),ct),await commands.Accept("co",versioned,ct),await commands.RecoverAcceptance("co",versioned,ct),await commands.RecoverAcceptance("co",versioned,ct,true),
        await commands.Derive("co",versioned,ct),await commands.RecoverDerivation("co",versioned,ct),await commands.SetPrice("so",new("v","line","1","IRR","key"),ct),await commands.Commit("so",versioned,ct),await commands.Plan(new("so","v","warehouse",[line]),ct),
        await commands.Destination("f",new("v","context","locality","address","key"),ct),await commands.Depart("f",new("v","key","line","warehouse","1","kg",DateTimeOffset.UnixEpoch),ct),
        await commands.Deliver("f",new("v","key","receiver",DateTimeOffset.UnixEpoch),ct) };
    if(results.Any(x=>x is not ObjectResult { StatusCode:503 })) Environment.ExitCode=1;
    using var authorizedContext=new ServiceCollection().AddSingleton<IEffectiveContextAccessor,TestCommandContext>()
        .AddSingleton(new RecordSuccessfulDelivery(new TestCommandContext(),null,null,null)).BuildServiceProvider();
    var denied=await new G12CheckpointCommands(authorizedContext).Deliver("f",new("v","key","receiver",DateTimeOffset.UnixEpoch),ct);
    if(denied is not ObjectResult { StatusCode:403 }) Environment.ExitCode=1;
    using var deniedAcceptance = new ServiceCollection().AddSingleton<IEffectiveContextAccessor,TestCommandContext>()
        .AddSingleton<ISalesOrderActionAuthorizer,DeniedAcceptance>()
        .AddSingleton(new SqlCustomerOrderMaintenance(new SalesOrderPersistenceContext(new DbContextOptionsBuilder<SalesOrderPersistenceContext>().Options))).BuildServiceProvider();
    var acceptanceController=new G12CheckpointCommands(deniedAcceptance);
    if(await acceptanceController.RecoverAcceptance("co",versioned,ct) is not ObjectResult {StatusCode:403} ||
       await acceptanceController.RecoverAcceptance("co",versioned,ct,true) is not ObjectResult {StatusCode:403})Environment.ExitCode=1;
    return;
}
if (args.Length == 1 && args[0] == "--verify-departure-contract")
{
    var reviewJson = """{"expectedVersion":"v","lineId":"line","warehouseId":"wh","amount":"2","uom":"EA","occurredAt":"2026-03-01T10:00:00+03:30"}""";
    var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
    if (JsonSerializer.Deserialize<DepartureReviewRequest>(reviewJson,jsonOptions)?.OccurredAt.ToUniversalTime() !=
        new DateTimeOffset(2026,3,1,6,30,0,TimeSpan.Zero)) Environment.ExitCode=1;
    try
    {
        JsonSerializer.Deserialize<DepartureReviewRequest>(reviewJson.Replace("+03:30","",StringComparison.Ordinal),jsonOptions);
        Environment.ExitCode=1;
    }
    catch (JsonException) { }
    using var host = WebApplication.CreateBuilder().Build();
    var commands = new G12CheckpointCommands(host.Services);
    var ct = CancellationToken.None;
    var key = new CustomerCreateKeyRecoveryRequest("key");
    var responses = new[]
    {
        await commands.DepartureWorkspace("f",ct),
        await commands.DepartureReadiness("f",new("v","line","warehouse","1","EA",DateTimeOffset.UnixEpoch),ct),
        await commands.RecoverDepartureByKey("f",key,ct),
        await commands.RecoverDepartureByKey("f",key,ct,true)
    };
    if(responses.Any(x=>x is not ObjectResult { StatusCode:503 })) Environment.ExitCode=1;
    return;
}
if (args.Length == 1 && args[0] == "--verify-delivery-contract")
{
    const string json = """{"expectedVersion":"v","receiver":"Receiver","occurredAt":"2026-03-01T10:00:00+03:30"}""";
    const string command = """{"expectedVersion":"v","idempotencyKey":"key","receiver":"Receiver","occurredAt":"2026-03-01T10:00:00+03:30"}""";
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
    var at = new DateTimeOffset(2026,3,1,6,30,0,TimeSpan.Zero);
    if (JsonSerializer.Deserialize<DeliveryRequest>(command,options)?.OccurredAt.ToUniversalTime()!=at ||
        JsonSerializer.Deserialize<DeliveryReviewRequest>(json,options)?.OccurredAt.ToUniversalTime()!=at) Environment.ExitCode=1;
    try { JsonSerializer.Deserialize<DeliveryReviewRequest>(json.Replace("+03:30","",StringComparison.Ordinal),options); Environment.ExitCode=1; }
    catch (JsonException) { }
    try { JsonSerializer.Deserialize<DeliveryRequest>(command.Replace("+03:30","",StringComparison.Ordinal),options); Environment.ExitCode=1; }
    catch (JsonException) { }
    using var host = WebApplication.CreateBuilder().Build();
    var controller = new G12CheckpointCommands(host.Services);
    var ct = CancellationToken.None;
    var unavailable = new[]
    {
        await controller.DeliveryWorkspace("f",null,ct),
        await controller.DeliveryWorkspace("f",new("v","Receiver",at),ct),
        await controller.RecoverDeliveryByKey("f",new("key"),ct),
        await controller.RecoverDeliveryByKey("f",new("key"),ct,true),
        await controller.ListDocuments(null,null,25,ct),
        await controller.ReadDocumentByNumber("DOC-000001",ct)
    };
    if (unavailable.Any(x=>x is not ObjectResult {StatusCode:503})) Environment.ExitCode=1;
    using var deniedServices = new ServiceCollection()
        .AddSingleton<IEffectiveContextAccessor,TestCommandContext>()
        .AddSingleton<IDeliveryHistoryAuthorizer,DeniedDocumentHistory>()
        .AddSingleton(new SqlFulfillmentPlanStore(new FulfillmentDbContext(new DbContextOptionsBuilder<FulfillmentDbContext>().Options)))
        .BuildServiceProvider();
    var deniedController = new G12CheckpointCommands(deniedServices);
    if(await deniedController.ListDocuments("DOC-000001",null,25,ct) is not ObjectResult {StatusCode:403} ||
       await deniedController.ListDocuments("DOC-999999",null,0,ct) is not ObjectResult {StatusCode:403}) Environment.ExitCode=1;
    return;
}
if (args.Length == 1 && args[0] == "--verify-command-security")
{
    var owner=new TestOwner("valid"); var security=new KeycloakCustomerOrderSecurity(new ValidatedPrincipalIdentityProvider(owner,owner),owner);
    var context=await security.GetAsync(CancellationToken.None);
    if(context?.Actor.Value!="actor" || context.Company.Value!="company-a" || !await security.CanCreateCustomerOrderAsync(context,CancellationToken.None) || await security.CanAcceptAsync(context,CancellationToken.None) || await security.CanMaintainAsync(context,CancellationToken.None)) Environment.ExitCode=1;
    if(await security.CanDeriveAsync(context!,CancellationToken.None) || await ((ISalesDraftAuthorizer)security).CanMaintainAsync(context!,CancellationToken.None) || await security.CanCommitAsync(context!,CancellationToken.None) || await security.CanPlanAsync(context!,CancellationToken.None) || await security.CanChangeDestinationAsync(context!,CancellationToken.None) || await security.CanDepartAsync(context!,CancellationToken.None) || await security.CanDeliverAsync(context!,CancellationToken.None)) Environment.ExitCode=1;
    var foreign=new TestCommandContext(); var other=await foreign.GetAsync(CancellationToken.None);
    if(other is null || await security.CanCreateCustomerOrderAsync(other,CancellationToken.None)) Environment.ExitCode=1;
    var denied=new KeycloakCustomerOrderSecurity(new ValidatedPrincipalIdentityProvider(owner,owner),null);
    if(await denied.CanCreateCustomerOrderAsync(context!,CancellationToken.None)) Environment.ExitCode=1;
    try { new ServiceCollection().AddKeycloakCustomerOrderSecurity(new("https://issuer","hamgam-api")); Environment.ExitCode=1; } catch(InvalidOperationException) { }
    return;
}
if (args.Length == 1 && args[0] == "--verify-dev-mapping")
{
    const string p="CheckpointA:DevelopmentSecurity:";
    var values=new Dictionary<string,string?> { [p+"Enabled"]="true",[p+"Authority"]="https://issuer.example",[p+"Audience"]="hamgam-api",
        [p+"Mappings:0:Subject"]="subject",[p+"Mappings:0:ActorId"]="actor",[p+"Mappings:0:CompanyId"]="company",[p+"Mappings:0:AllowCreate"]="true",[p+"Mappings:0:AllowAccept"]="false" };
    IConfiguration Config()=>new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    if(Hamgam.ApiHost.DevelopmentCustomerOrderSecurity.TryLoad(Config(),false,out _,out _)) Environment.ExitCode=1;
    if(!Hamgam.ApiHost.DevelopmentCustomerOrderSecurity.TryLoad(Config(),true,out var mapping,out _) || mapping is null) { Environment.ExitCode=1; return; }
    if((await mapping.FindAsync("https://issuer.example","subject",CancellationToken.None)).Count!=1 || (await mapping.FindAsync("https://wrong","subject",CancellationToken.None)).Count!=0 || (await mapping.FindAsync("https://issuer.example","other",CancellationToken.None)).Count!=0) Environment.ExitCode=1;
    var identity=new TrustedIdentity(new("actor"),new("company"));
    if(await mapping.EvaluateAsync(identity,CustomerOrderCommand.Create,CancellationToken.None)!=ReadPolicyDecision.Allow || await mapping.EvaluateAsync(identity,CustomerOrderCommand.Accept,CancellationToken.None)!=ReadPolicyDecision.Deny ||
        await mapping.EvaluateAsync(new(new("actor"),new("other")),CustomerOrderCommand.Create,CancellationToken.None)!=ReadPolicyDecision.Deny || await mapping.ResolveAsync(new ActorId("other"),CancellationToken.None) is not null) Environment.ExitCode=1;
    if(await mapping.EvaluateAsync(identity,CustomerOrderCommand.DeriveSalesOrder,CancellationToken.None)!=ReadPolicyDecision.Deny) Environment.ExitCode=1;
    values[p+"Mappings:0:AllowDerive"]="true";
    if(Hamgam.ApiHost.DevelopmentCustomerOrderSecurity.TryLoad(Config(),true,out _,out _)) Environment.ExitCode=1;
    values[p+"Mappings:0:AdditionalGrantsOwnerApproved"]="true";
    if(!Hamgam.ApiHost.DevelopmentCustomerOrderSecurity.TryLoad(Config(),true,out var approved,out _) || approved is null || await approved.EvaluateAsync(identity,CustomerOrderCommand.DeriveSalesOrder,CancellationToken.None)!=ReadPolicyDecision.Allow || await approved.EvaluateAsync(identity,CustomerOrderCommand.CommitSalesOrder,CancellationToken.None)!=ReadPolicyDecision.Deny || await approved.EvaluateAsync(new(new("actor"),new("other")),CustomerOrderCommand.DeriveSalesOrder,CancellationToken.None)!=ReadPolicyDecision.Deny) Environment.ExitCode=1;
    values.Remove(p+"Mappings:0:AllowDerive"); values.Remove(p+"Mappings:0:AdditionalGrantsOwnerApproved");
    values[p+"Mappings:1:Subject"]="duplicate";
    if(Hamgam.ApiHost.DevelopmentCustomerOrderSecurity.TryLoad(Config(),true,out _,out _)) Environment.ExitCode=1;
    values.Remove(p+"Mappings:1:Subject"); values.Remove(p+"Mappings:0:AllowAccept");
    if(Hamgam.ApiHost.DevelopmentCustomerOrderSecurity.TryLoad(Config(),true,out _,out _)) Environment.ExitCode=1;
    values[p+"Mappings:0:AllowAccept"]="false"; values[p+"Mappings:0:ActorId"]="";
    if(Hamgam.ApiHost.DevelopmentCustomerOrderSecurity.TryLoad(Config(),true,out _,out var diagnostic) || diagnostic.Contains("subject",StringComparison.OrdinalIgnoreCase) && diagnostic.Contains("issuer.example",StringComparison.Ordinal)) Environment.ExitCode=1;
    return;
}
if (args.Length == 1 && args[0] == "--verify-security-models")
{
    using var security=new SecurityReadContext(new DbContextOptionsBuilder<SecurityReadContext>().UseSqlServer().Options);
    using var instance=new InstanceReadContext(new DbContextOptionsBuilder<InstanceReadContext>().UseSqlServer().Options);
    if (security.Model.FindEntityType(typeof(ActorRow)) is null || security.Model.FindEntityType(typeof(ExternalIdentityRow)) is null || security.Model.FindEntityType(typeof(ActorAccessRow)) is null || instance.Model.FindEntityType(typeof(InstanceCompanyRow)) is null) Environment.ExitCode=1;
    try { security.SaveChanges(); Environment.ExitCode=1; } catch (InvalidOperationException) { }
    using var cancellation=new CancellationTokenSource(); cancellation.Cancel();
    try { await new SecurityActorDirectory(security).FindAsync("issuer","subject",cancellation.Token); Environment.ExitCode=1; } catch (OperationCanceledException) { }
    try { await new InstanceCompanyReader(instance,"instance").ResolveAsync(cancellation.Token); Environment.ExitCode=1; } catch (OperationCanceledException) { }
    return;
}
if (args.Length == 1 && args[0] == "--verify-jwt-settings")
{
    foreach (var settings in new[] { new KeycloakReadSettings("", "hamgam-api"), new KeycloakReadSettings("http://issuer", "hamgam-api"), new KeycloakReadSettings("https://issuer", ""), new KeycloakReadSettings("https://issuer", "other-api") }) {
        try { new ServiceCollection().AddG12KeycloakRead(settings); Environment.ExitCode=1; } catch (ArgumentException) { }
    }
    return;
}
if (args.Length == 1 && args[0] == "--verify-cancellation")
{
    using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
    var owner = new TestOwner("valid"); var reads = G12ReadComposition.Create(owner,owner,owner,owner,owner);
    try { await reads.CustomerAsync("co",cancellation.Token); Environment.ExitCode=1; } catch (OperationCanceledException) { }
    try { await reads.SalesAsync("so",cancellation.Token); Environment.ExitCode=1; } catch (OperationCanceledException) { }
    try { await new AuthoritativeActorResolver(owner).ResolveAsync("issuer","subject",cancellation.Token); Environment.ExitCode=1; } catch (OperationCanceledException) { }
    return;
}
if (args.Length != 1 || args[0] != "--isolated-read-tests") return;
var builder=WebApplication.CreateBuilder(Array.Empty<string>());
builder.Configuration.Sources.Clear();
builder.WebHost.ConfigureKestrel(x=>x.Listen(IPAddress.Loopback,0));
builder.Services.AddControllers().ConfigureApplicationPartManager(x=>x.FeatureProviders.Add(new ExplicitControllers())).AddJsonOptions(x=>x.JsonSerializerOptions.DefaultIgnoreCondition=JsonIgnoreCondition.WhenWritingNull);
var mode=Environment.GetEnvironmentVariable("G12_READ_TEST_MODE") ?? "valid";
var jwt=mode.StartsWith("jwt",StringComparison.Ordinal); var jwtKeys=jwt ? new TestJwtKeys() : null;
builder.Services.AddSingleton(new TestOwner(mode));
if(jwt) {
    builder.Services.AddG12KeycloakRead(new(TestJwtKeys.Issuer,TestJwtKeys.Audience));
    builder.Services.PostConfigure<JwtBearerOptions>(KeycloakReadAuthentication.Scheme,o=> {
        var documents=new HttpDocumentRetriever(new HttpClient(new TestOidcHandler(jwtKeys!))) { RequireHttps=true };
        o.ConfigurationManager=new ConfigurationManager<OpenIdConnectConfiguration>(TestJwtKeys.Issuer+"/.well-known/openid-configuration",new OpenIdConnectConfigurationRetriever(),documents);
        o.Events.OnAuthenticationFailed=ctx=>{TestJwtDiagnostics.Failure=ctx.Exception.ToString();return Task.CompletedTask;};
    });
    builder.Services.AddHttpContextAccessor(); builder.Services.AddScoped<IG12ValidatedPrincipalSource,KeycloakPrincipalSource>();
    if(mode!="jwt-no-actor-binding") { builder.Services.AddSingleton<IExternalActorDirectory>(s=>s.GetRequiredService<TestOwner>()); builder.Services.AddScoped<IExternalActorResolver>(s=>new AuthoritativeActorResolver(s.GetService<IExternalActorDirectory>())); }
    if(mode!="jwt-no-instance-binding") builder.Services.AddSingleton<IInstanceCompanyResolver>(s=>s.GetRequiredService<TestOwner>());
    if(mode!="jwt-no-membership-binding") builder.Services.AddSingleton<IActorCompanyResolver>(s=>s.GetRequiredService<TestOwner>());
    builder.Services.AddScoped<IG12IdentityMapper>(s=>new KeycloakIdentityMapper(s.GetService<IExternalActorResolver>(),s.GetService<IInstanceCompanyResolver>(),s.GetService<IActorCompanyResolver>()));
} else {
    if (mode != "missing-identity") builder.Services.AddSingleton<IG12ValidatedPrincipalSource>(s=>s.GetRequiredService<TestOwner>());
    if (mode != "missing-mapper") builder.Services.AddSingleton<IG12IdentityMapper>(s=>s.GetRequiredService<TestOwner>());
}
if (mode != "missing-authorizer" && mode != "jwt-no-policy") builder.Services.AddSingleton<IG12ReadPolicy>(s=>s.GetRequiredService<TestOwner>());
if (mode != "missing-reader" && mode != "jwt-missing-reader") {
    if(mode.StartsWith("material",StringComparison.Ordinal)) { builder.Services.AddSingleton<ICustomerOrderReadMaterialSource>(s=>s.GetRequiredService<TestOwner>()); builder.Services.AddSingleton<IVersionedCustomerOrderReader,CustomerOrderMaterialReader>(); }
    else builder.Services.AddSingleton<IVersionedCustomerOrderReader>(s=>s.GetRequiredService<TestOwner>());
    builder.Services.AddSingleton<ISalesOrderReader>(s=>s.GetRequiredService<TestOwner>());
    builder.Services.AddSingleton<IDeliveryHistoryReader>(s=>s.GetRequiredService<TestOwner>());
}
builder.Services.AddScoped(s=>G12ReadComposition.Create(s.GetService<IG12ValidatedPrincipalSource>(),s.GetService<IG12IdentityMapper>(),s.GetService<IG12ReadPolicy>(),s.GetService<IVersionedCustomerOrderReader>(),s.GetService<ISalesOrderReader>(),s.GetService<IDeliveryHistoryReader>()));
var app=builder.Build(); if(jwt) {
    app.UseAuthentication(); app.MapGet("/_test/token/{kind}",(string kind)=>Results.Text(jwtKeys!.Token(kind))); app.MapGet("/_test/auth-diagnostic",()=>Results.Text(TestJwtDiagnostics.Failure??"none"));
    app.MapGet("/_test/dev-command-policy",async (IHttpContextAccessor contexts,CancellationToken ct)=> {
        const string prefix="CheckpointA:DevelopmentSecurity:";
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { [prefix+"Enabled"]="true",[prefix+"Authority"]=TestJwtKeys.Issuer,[prefix+"Audience"]=TestJwtKeys.Audience,
            [prefix+"Mappings:0:Subject"]="external-test-subject",[prefix+"Mappings:0:ActorId"]="test-actor",[prefix+"Mappings:0:CompanyId"]="test-company",[prefix+"Mappings:0:AllowCreate"]="true",[prefix+"Mappings:0:AllowAccept"]="false" }).Build();
        if(!Hamgam.ApiHost.DevelopmentCustomerOrderSecurity.TryLoad(config,true,out var map,out _) || map is null) return Results.StatusCode(503);
        var source=new KeycloakPrincipalSource(contexts); var mapper=new KeycloakIdentityMapper(new AuthoritativeActorResolver(map),map,map);
        var security=new KeycloakCustomerOrderSecurity(new ValidatedPrincipalIdentityProvider(source,mapper),map);
        var context=await security.GetAsync(ct); if(context is null) return Results.Unauthorized();
        return Results.Ok(new { create=await security.CanCreateCustomerOrderAsync(context,ct),accept=await security.CanAcceptAsync(context,ct) });
    });
} app.MapControllers();
// Explicit test-only opt-in; the bundle is never registered in the production Host.
var bundle=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../prototypes/g12-rtl/.test-build/test-order-read.js"));
if (Environment.GetEnvironmentVariable("G12_READ_TEST_UI")=="1" && File.Exists(bundle)) {
    app.MapGet("/_test/read-ui",()=>Results.Content("<!doctype html><html lang='fa' dir='rtl'><meta charset='utf-8'><meta name='viewport' content='width=device-width,initial-scale=1'><div id='root'></div><link rel='stylesheet' href='/_test/read-ui.css'><script type='module' src='/_test/read-ui.js'></script></html>","text/html; charset=utf-8"));
    app.MapGet("/_test/read-ui.js",()=>Results.File(bundle,"text/javascript; charset=utf-8"));
    app.MapGet("/_test/read-ui.css",()=>Results.File(Path.ChangeExtension(bundle,".css"),"text/css; charset=utf-8"));
}
await app.StartAsync();
Console.WriteLine("READ_TEST_URL="+app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single());
await app.WaitForShutdownAsync();

sealed class ExplicitControllers : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature) { feature.Controllers.Add(typeof(CustomerOrderReadController).GetTypeInfo()); feature.Controllers.Add(typeof(SalesOrderReadController).GetTypeInfo()); feature.Controllers.Add(typeof(DeliveryDocumentReadController).GetTypeInfo()); }
}
sealed class DeniedDocumentHistory : IDeliveryHistoryAuthorizer
{
    public ValueTask<bool> CanReadAsync(IEffectiveContext context,CancellationToken ct) => ValueTask.FromResult(false);
}
sealed class DeniedAcceptance : ISalesOrderActionAuthorizer
{
    public ValueTask<bool> CanAcceptAsync(IEffectiveContext context,CancellationToken ct)=>ValueTask.FromResult(false);
    public ValueTask<bool> CanMaintainAsync(IEffectiveContext context,CancellationToken ct)=>ValueTask.FromResult(false);
}
sealed class TestCommandContext : IEffectiveContextAccessor
{
    private sealed record Context(ActorId Actor,CompanyId Company) : IEffectiveContext;
    public ValueTask<IEffectiveContext?> GetAsync(CancellationToken ct) => ValueTask.FromResult<IEffectiveContext?>(new Context(new("actor"),new("company-other")));
}
sealed class TestOwner(string mode) : IG12ValidatedPrincipalSource, IG12IdentityMapper, IG12ReadPolicy, IVersionedCustomerOrderReader, ISalesOrderReader, IExternalActorDirectory, IInstanceCompanyResolver, IActorCompanyResolver, ICustomerOrderReadMaterialSource, IDeliveryHistoryReader, ICustomerOrderCommandPolicy
{
    private readonly CompanyId company=new("company-a");
    public ValueTask<ReadPolicyDecision> EvaluateAsync(TrustedIdentity identity,CustomerOrderCommand action,CancellationToken ct) => ValueTask.FromResult(action==CustomerOrderCommand.Create ? ReadPolicyDecision.Allow : ReadPolicyDecision.Deny);
    public ValueTask<DeliveryHistoryFacts?> ByFulfillmentAsync(CompanyId c,FulfillmentId id,CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<DeliveryHistoryFacts?> ByDeliveryAsync(CompanyId c,DeliveryId id,CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<DeliveryHistoryFacts?> ByNumberAsync(CompanyId c,DeliveryDocumentNumber id,CancellationToken ct) => throw new NotSupportedException();
    public ValueTask<DeliveryHistoryFacts?> ByDocumentAsync(CompanyId c,DeliveryDocumentId id,CancellationToken ct)
    {
        if(id.Value!="doc") return ValueTask.FromResult<DeliveryHistoryFacts?>(null);
        var delivery=new SuccessfulDelivery(new("delivery"),mode=="foreign"?new("company-b"):company,new("fulfillment"),"receiver",new([1,2]),new("actor"),DateTimeOffset.UnixEpoch,[new(new("line"),"sales-line",new(2,new("kg")))]);
        return ValueTask.FromResult<DeliveryHistoryFacts?>(new(delivery,new(new("doc"),new("DOC-1"),delivery)));
    }
    public ValueTask<PrincipalResolution> ResolveAsync(CancellationToken ct) { ct.ThrowIfCancellationRequested(); if(mode=="identity-throw") throw new InvalidOperationException("private identity details"); return ValueTask.FromResult(mode switch {
        "invalid-identity" => new PrincipalResolution(PrincipalStatus.Unauthenticated),
        "identity-unavailable" => new PrincipalResolution(PrincipalStatus.Unavailable),
        "invalid-principal" => new PrincipalResolution(PrincipalStatus.Validated,new ClaimsPrincipal(new ClaimsIdentity())),
        _ => new PrincipalResolution(PrincipalStatus.Validated,new ClaimsPrincipal(new ClaimsIdentity("test-only"))) }); }
    public ValueTask<TrustedIdentity?> MapAsync(ClaimsPrincipal p, CancellationToken ct) => ValueTask.FromResult<TrustedIdentity?>(mode switch {
        "missing-actor" => new TrustedIdentity(null!,company), "missing-company" => new TrustedIdentity(new("actor"),null!),
        _ => new TrustedIdentity(new("actor"),company) });
    public ValueTask<ReadPolicyDecision> EvaluateAsync(TrustedIdentity c, G12ReadResource r, CancellationToken ct) => mode=="authorizer-throw" ? throw new InvalidOperationException("private authorization details") : ValueTask.FromResult(mode switch { "denied" or "jwt-denied" => ReadPolicyDecision.Deny, "jwt-co-only" when r==G12ReadResource.SalesOrder => ReadPolicyDecision.Deny, "jwt-so-only" when r==G12ReadResource.CustomerOrder => ReadPolicyDecision.Deny, "policy-unavailable" => ReadPolicyDecision.Unavailable, _ => ReadPolicyDecision.Allow });
    public ValueTask<IReadOnlyList<ExternalActorMapping>> FindAsync(string issuer,string subject,CancellationToken ct) {
        ct.ThrowIfCancellationRequested();
        if(mode=="jwt-directory-failure") throw new InvalidOperationException("private directory failure");
        IReadOnlyList<ExternalActorMapping> rows=mode switch {
            "jwt-unknown-actor" => [],
            "jwt-inactive-actor" => [new(issuer,subject,new("actor"),false)],
            "jwt-ambiguous-actor" => [new(issuer,subject,new("actor"),true),new(issuer,subject,new("actor-2"),false)],
            "jwt-inconsistent-actor" => [new(issuer,"different-subject",new("actor"),true)],
            _ => [new(issuer,subject,new("actor"),true)] };
        return ValueTask.FromResult(rows);
    }
    ValueTask<CompanyId?> IInstanceCompanyResolver.ResolveAsync(CancellationToken ct) => ValueTask.FromResult<CompanyId?>(mode=="jwt-no-company" ? null : company);
    public ValueTask<CompanyId?> ResolveAsync(ActorId actor,CancellationToken ct) => ValueTask.FromResult<CompanyId?>(mode=="jwt-other-membership" ? new("company-b") : company);
    private CustomerOrder Order() => new CustomerOrder(new(mode=="wrong-id" ? "other-co" : "co"),mode is "foreign" or "jwt-foreign" ? new("company-b") : company,new("relationship"),new("CO-1")).AddLine(new(new("line"),new("good"),new(2,new("kg"))));
    public ValueTask<VersionedCustomerOrder?> FindAsync(CompanyId c, CustomerOrderId id, CancellationToken ct)
    {
        if (mode=="throw") throw new InvalidOperationException("private provider details");
        return ValueTask.FromResult<VersionedCustomerOrder?>(id.Value=="co" ? new(mode=="null-order" ? null! : Order().Accept(new("actor"),DateTimeOffset.UnixEpoch),mode=="null-version" ? null! : new(mode is "bad-version" or "jwt-bad-version" ? "" : "co-version")) : null);
    }
    ValueTask<CustomerOrderReadMaterial?> ICustomerOrderReadMaterialSource.FindAsync(CompanyId c, CustomerOrderId id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested(); if(id.Value!="co") return ValueTask.FromResult<CustomerOrderReadMaterial?>(null);
        var order=Order().Accept(new("actor"),DateTimeOffset.UnixEpoch);
        return ValueTask.FromResult<CustomerOrderReadMaterial?>(new(order.Id,mode=="material-foreign" ? new("company-b") : order.Company,order.Relationship,order.BusinessNumber,
            order.Lines,order.State,mode=="material-invalid" ? null : order.Acceptance,order.Rejection,new(mode=="material-version" ? "" : "co-version")));
    }
    public ValueTask<VersionedSalesOrder?> FindAsync(CompanyId c, SalesOrderId id, CancellationToken ct)
    {
        if (mode=="throw") throw new InvalidOperationException("private provider details");
        if (id.Value!="so") return ValueTask.FromResult<VersionedSalesOrder?>(null);
        var source=Order().Accept(new("actor"),DateTimeOffset.UnixEpoch);
        var order=SalesOrderDraft.Derive(new(mode=="wrong-id" ? "other-so" : "so"),source.Company,new("SO-1"),source,new Dictionary<CustomerOrderLineId,SalesOrderLineId>{{new("line"),new("sales-line")}});
        if(mode=="direct") order=SalesOrderDraft.CreateDirect(new("so"),source.Company,new("SO-1"),source.Relationship);
        if(mode=="committed") order=order.SetPrice(new("sales-line"),new(12,new("IRR"))).Commit(new("actor"),DateTimeOffset.UnixEpoch,
            new(source.Company,source.Relationship,true,true,new[] { source.Lines[0].Product },new(CommittedPartyKind.Person,"party"),
                new Dictionary<CustomerOrderProductReference,CommittedProductKind> { [source.Lines[0].Product]=CommittedProductKind.Good }));
        return ValueTask.FromResult<VersionedSalesOrder?>(new(mode=="null-order" ? null! : order,mode=="null-version" ? null! : new(mode=="bad-version" ? "" : "so-version")));
    }
}
