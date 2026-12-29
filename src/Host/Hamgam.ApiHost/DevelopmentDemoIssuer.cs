using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Hamgam.ApiHost.G12;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace Hamgam.ApiHost;

// Explicit opt-in, single-user Development-only local identity service. This
// issues signed short-lived JWTs; it does not grant any business action. The
// existing Actor/Company resolver and individual command policies remain in force.
public sealed class DevelopmentDemoIssuer
{
    private readonly byte[] signing=RandomNumberGenerator.GetBytes(64);
    private readonly byte[] usernameHash,passwordHash;
    private readonly string issuer,subject;
    private int attempts;
    private DateTimeOffset window=DateTimeOffset.UtcNow;
    private readonly object sync=new();
    private DevelopmentDemoIssuer(string issuer,string subject,string username,string password)
    {this.issuer=issuer;this.subject=subject;usernameHash=SHA256.HashData(Encoding.UTF8.GetBytes(username));passwordHash=SHA256.HashData(Encoding.UTF8.GetBytes(password));}
    public static DevelopmentDemoIssuer? Create(IConfiguration config,IHostEnvironment environment)
    {
        if(!environment.IsDevelopment() || !string.Equals(config["HAMGAM_DEMO_AUTH_MODE"],"local",StringComparison.Ordinal))return null;
        var user=config["HAMGAM_DEMO_USERNAME"];var password=config["HAMGAM_DEMO_PASSWORD"];var issuer=config["CheckpointA:DevelopmentSecurity:Authority"];var subject=config["CheckpointA:DevelopmentSecurity:Mappings:0:Subject"];
        if(string.IsNullOrWhiteSpace(user) || user.Length>128 || string.IsNullOrEmpty(password) || password.Length<20 || password.Length>512 || string.IsNullOrWhiteSpace(subject) || !Uri.TryCreate(issuer,UriKind.Absolute,out var uri) || uri.Scheme!=Uri.UriSchemeHttps)throw new InvalidOperationException("Demo identity needs an explicit user, secret, subject and HTTPS-form issuer.");
        return new(issuer,subject,user,password);
    }
    public void Configure(JwtBearerOptions options)
    {
        // The key is process-local and never exposed to the browser. Clearing
        // Authority prevents any external metadata fetch in this demo mode.
        options.Authority=null;options.MetadataAddress=null!;options.ConfigurationManager=null;options.Configuration=null;
        options.TokenValidationParameters.IssuerSigningKey=new SymmetricSecurityKey(signing);
        options.TokenValidationParameters.ValidAlgorithms=[SecurityAlgorithms.HmacSha256];
    }
    private bool Allowed() {lock(sync){var now=DateTimeOffset.UtcNow;if(now-window>TimeSpan.FromMinutes(1)){window=now;attempts=0;}return ++attempts<=12;}}
    public async Task HandleAsync(HttpContext http)
    {
        http.Response.Headers.CacheControl="no-store";
        if(!HttpMethods.IsPost(http.Request.Method) || http.Connection.RemoteIpAddress is not { } remote || !IPAddress.IsLoopback(remote) || http.Request.ContentLength is null or >2048 || !http.Request.HasJsonContentType()) {http.Response.StatusCode=404;return;}
        if(!Allowed()){http.Response.StatusCode=429;return;}
        Credentials? credentials;
        try {credentials=await http.Request.ReadFromJsonAsync<Credentials>(http.RequestAborted);}catch(System.Text.Json.JsonException){http.Response.StatusCode=400;return;}
        var user=SHA256.HashData(Encoding.UTF8.GetBytes(credentials?.Username ?? ""));var password=SHA256.HashData(Encoding.UTF8.GetBytes(credentials?.Password ?? ""));
        if(!CryptographicOperations.FixedTimeEquals(user,usernameHash) | !CryptographicOperations.FixedTimeEquals(password,passwordHash)) {await Task.Delay(300,http.RequestAborted);http.Response.StatusCode=401;return;}
        var now=DateTime.UtcNow;var header=new JwtHeader(new SigningCredentials(new SymmetricSecurityKey(signing),SecurityAlgorithms.HmacSha256)) {["typ"]="at+jwt"};
        const int accessTokenSeconds=30*60;
        var payload=new JwtPayload(issuer,KeycloakReadAuthentication.ApiAudience,[new Claim("sub",subject),new Claim("azp",KeycloakReadAuthentication.AllowedClient)],now,now.AddSeconds(accessTokenSeconds),now);
        var token=new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(header,payload));
        await http.Response.WriteAsJsonAsync(new {access_token=token,token_type="Bearer",expires_in=accessTokenSeconds},http.RequestAborted);
    }
    private sealed record Credentials(string? Username,string? Password);
}

// The local demo needs a Fulfillment read binding. It requires every existing
// relevant read grant and never grants access merely because demo mode is on.
public sealed class DemoFulfillmentReadAuthorizer(Hamgam.ApiHost.G12.KeycloakCustomerOrderSecurity security) : Hamgam.Application.Fulfillment.IFulfillmentProgressAuthorizer
{
    public async ValueTask<bool> CanReadAsync(Hamgam.Application.Security.IEffectiveContext context,CancellationToken ct) =>
        await ((Hamgam.Application.Visibility.IVisibilityAuthorizer)security).CanReadOperationsAttentionAsync(context,ct)
        && await ((Hamgam.Application.Sales.ISalesDraftAuthorizer)security).CanReadAsync(context,ct)
        && await ((Hamgam.Application.Inventory.IReservationAuthorizer)security).CanReadAsync(context,ct)
        && await ((Hamgam.Application.Inventory.IStockDepartureHistoryAuthorizer)security).CanReadAsync(context,ct)
        && await ((Hamgam.Application.Fulfillment.IDeliveryHistoryAuthorizer)security).CanReadAsync(context,ct);
}
