using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Hamgam.G12HttpFixture;
using System.Net;

// Deliberate opt-in, separate executable, no production Host or database registration.
if (args.Length != 1 || args[0] != "--fixture-only") { Console.Error.WriteLine("TEST-ONLY host requires --fixture-only"); return; }
var builder = WebApplication.CreateBuilder(Array.Empty<string>());
builder.Configuration.Sources.Clear();
builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0));
builder.Services.AddControllers().AddJsonOptions(options => { options.JsonSerializerOptions.UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow; options.JsonSerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull; });
builder.Services.AddSingleton<FixtureOwner>();
var app = builder.Build();
app.Use(async (context, next) => { context.Response.Headers["X-Hamgam-Fixture"] = "TEST-ONLY-NON-AUTHORITATIVE"; await next(); });
app.MapControllers();
// Optional test-only browser fixture, enabled only through an explicitly supplied local bundle.
var fixtureBundle = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../g12-rtl/.test-build/test-http-demo.js"));
if (Environment.GetEnvironmentVariable("HAMGAM_FIXTURE_UI") == "1" && File.Exists(fixtureBundle))
{
    app.MapGet("/_fixture/ui", () => Results.Content("<!doctype html><html lang='fa' dir='rtl'><meta charset='utf-8'><meta name='viewport' content='width=device-width, initial-scale=1'><title>TEST ONLY</title><link rel='stylesheet' href='/_fixture/ui.css'><div id='root'></div><script type='module' src='/_fixture/ui.js'></script></html>", "text/html; charset=utf-8"));
    app.MapGet("/_fixture/ui.js", () => Results.File(fixtureBundle, "text/javascript; charset=utf-8"));
    app.MapGet("/_fixture/ui.css", () => Results.File(Path.ChangeExtension(fixtureBundle, ".css"), "text/css; charset=utf-8"));
}
await app.StartAsync();
var addresses = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses;
Console.WriteLine($"FIXTURE_URL={addresses.Single()}");
await app.WaitForShutdownAsync();
