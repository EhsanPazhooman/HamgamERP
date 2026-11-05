var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
// No trusted identity source or use-case authorization is approved yet.
// Deny every request until a separately approved boundary replaces this guard.
app.Run(context =>
{
    context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
    context.Response.Headers.CacheControl = "no-store";
    return Task.CompletedTask;
});

app.Run();
