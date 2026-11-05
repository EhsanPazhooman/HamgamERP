using Xunit;

namespace Hamgam.ArchitectureTests;

// Source-level checks complement the project graph; they do not prove runtime isolation.
public sealed class PersistenceBoundaryTests
{
    private static readonly string[] Modules = ["Party", "Product", "Sales", "Fulfillment", "Inventory"];

    [Fact]
    public void Module_context_sources_declare_their_own_distinct_schema_and_typed_options()
    {
        var root = FindRoot();
        var schemas = new HashSet<string>(StringComparer.Ordinal);
        foreach (var module in Modules)
        {
            var path = Path.Combine(root, "src", "Modules", module, $"Hamgam.{module}", "Persistence", $"{module}DbContext.cs");
            var source = File.ReadAllText(path);
            var schema = module.ToLowerInvariant();
            Assert.True(schemas.Add(schema));
            Assert.Contains($"namespace Hamgam.{module}.Persistence;", source);
            Assert.Contains($"DbContextOptions<{module}DbContext>", source);
            Assert.Contains($"modelBuilder.HasDefaultSchema(\"{schema}\")", source);
            foreach (var other in Modules.Where(name => name != module))
                Assert.DoesNotContain($"Hamgam.{other}.Persistence", source);
        }
        Assert.Equal(5, schemas.Count);
    }

    [Fact]
    public void Host_source_retains_the_deny_guard_and_no_database_startup_or_routes()
    {
        var host = Path.Combine(FindRoot(), "src", "Host", "Hamgam.ApiHost");
        var startup = File.ReadAllText(Path.Combine(host, "Program.cs"));
        Assert.Contains("StatusCodes.Status503ServiceUnavailable", startup);
        Assert.Contains("no-store", startup);
        foreach (var file in Directory.GetFiles(host, "*.cs", SearchOption.TopDirectoryOnly))
        {
            var source = File.ReadAllText(file);
            foreach (var forbidden in new[] { ".Migrate(", ".MigrateAsync(", ".EnsureCreated(", ".EnsureCreatedAsync(", ".MapGet(", ".MapPost(", ".MapPut(", ".MapDelete(", ".MapControllers(" })
                Assert.DoesNotContain(forbidden, source);
        }
    }

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "HamgamERP.sln")))
                return directory.FullName;
        throw new InvalidOperationException("Could not locate repository root.");
    }
}
