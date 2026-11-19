using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Hamgam.ApiHost.G12;
using Microsoft.IdentityModel.Tokens;

// Synthetic issuer only. The controlled handler supplies OIDC discovery and JWKS in-process;
// it never opens an external connection and is not a Keycloak deployment.
sealed class TestJwtKeys
{
    public const string Issuer="https://test-issuer.example";
    public const string Audience="hamgam-api";
    private readonly RSA rsa=RSA.Create(2048), other=RSA.Create(2048);
    public string Jwks { get { var p=rsa.ExportParameters(false);return JsonSerializer.Serialize(new { keys=new[] { new { kty="RSA",kid="test-key",use="sig",alg="RS256",n=Base64UrlEncoder.Encode(p.Modulus),e=Base64UrlEncoder.Encode(p.Exponent) } } }); } }
    public string Token(string kind)
    {
        var claims=new List<Claim>(); if(kind!="missing-sub") claims.Add(new("sub",kind=="unmapped-sub" ? "other-test-subject" : "external-test-subject"));
        if(kind!="missing-azp") claims.Add(new("azp",kind=="wrong-client" ? "other-client" : "hamgam-web"));
        if(kind=="duplicate-azp") claims.Add(new("azp","hamgam-web"));
        var key=new RsaSecurityKey(kind=="modified-signature" ? other : rsa) { KeyId="test-key" };
        var token=new JwtSecurityToken(kind=="wrong-issuer" ? "https://wrong.example" : Issuer,kind=="wrong-audience" ? "other-api" : kind=="audience-trailing-slash" ? Audience+"/" : Audience,
            claims,DateTime.UtcNow.AddMinutes(-10),kind=="expired" ? DateTime.UtcNow.AddMinutes(-5) : DateTime.UtcNow.AddMinutes(5),
            kind=="unsigned" ? null : new SigningCredentials(key,SecurityAlgorithms.RsaSha256));
        token.Header["typ"]=kind is "wrong-type" or "id-token" ? "JWT" : "at+jwt";
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
sealed class TestOidcHandler(TestJwtKeys keys) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        string? body=request.RequestUri?.AbsoluteUri switch {
            TestJwtKeys.Issuer+"/.well-known/openid-configuration" => JsonSerializer.Serialize(new { issuer=TestJwtKeys.Issuer,jwks_uri=TestJwtKeys.Issuer+"/jwks",response_types_supported=new[]{"code"},subject_types_supported=new[]{"public"},id_token_signing_alg_values_supported=new[]{"RS256"} }),
            TestJwtKeys.Issuer+"/jwks" => keys.Jwks, _ => null };
        return Task.FromResult(body is null ? new HttpResponseMessage(HttpStatusCode.NotFound) : new HttpResponseMessage(HttpStatusCode.OK) { Content=new StringContent(body,Encoding.UTF8,"application/json") });
    }
}
static class TestJwtDiagnostics { public static string? Failure; }
