using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Xunit;

namespace Hamgam.ArchitectureTests;

public sealed class ProjectReferenceRulesTests
{
    private const string ArchitectureProject = "Hamgam.ArchitectureTests";
    private static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;

    private static readonly IReadOnlyDictionary<string, string> ExpectedProjectPaths =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Hamgam.Foundation.Contracts"] = "src/Foundation/Hamgam.Foundation.Contracts/Hamgam.Foundation.Contracts.csproj",
            ["Hamgam.Party"] = "src/Modules/Party/Hamgam.Party/Hamgam.Party.csproj",
            ["Hamgam.Product"] = "src/Modules/Product/Hamgam.Product/Hamgam.Product.csproj",
            ["Hamgam.Sales"] = "src/Modules/Sales/Hamgam.Sales/Hamgam.Sales.csproj",
            ["Hamgam.Fulfillment"] = "src/Modules/Fulfillment/Hamgam.Fulfillment/Hamgam.Fulfillment.csproj",
            ["Hamgam.Inventory"] = "src/Modules/Inventory/Hamgam.Inventory/Hamgam.Inventory.csproj",
            ["Hamgam.Application"] = "src/Application/Hamgam.Application/Hamgam.Application.csproj",
            ["Hamgam.ApiHost"] = "src/Host/Hamgam.ApiHost/Hamgam.ApiHost.csproj",
            [ArchitectureProject] = "tests/Hamgam.ArchitectureTests/Hamgam.ArchitectureTests.csproj",
            ["Hamgam.G08Foundation.Tests"] = "tests/Hamgam.G08Foundation.Tests/Hamgam.G08Foundation.Tests.csproj",
            ["Hamgam.G09Foundation.Tests"] = "tests/Hamgam.G09Foundation.Tests/Hamgam.G09Foundation.Tests.csproj"
        };

    private static readonly IReadOnlyDictionary<string, string[]> ExpectedDependencies =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Hamgam.Foundation.Contracts"] = [],
            ["Hamgam.Party"] = ["Hamgam.Foundation.Contracts"],
            ["Hamgam.Product"] = ["Hamgam.Foundation.Contracts"],
            ["Hamgam.Sales"] = ["Hamgam.Foundation.Contracts"],
            ["Hamgam.Fulfillment"] = ["Hamgam.Foundation.Contracts"],
            ["Hamgam.Inventory"] = ["Hamgam.Foundation.Contracts"],
            ["Hamgam.Application"] =
            [
                "Hamgam.Foundation.Contracts",
                "Hamgam.Party",
                "Hamgam.Product",
                "Hamgam.Sales",
                "Hamgam.Fulfillment",
                "Hamgam.Inventory"
            ],
            ["Hamgam.ApiHost"] = ["Hamgam.Application"],
            [ArchitectureProject] = [],
            ["Hamgam.G08Foundation.Tests"] = ["Hamgam.Sales", "Hamgam.Application"],
            ["Hamgam.G09Foundation.Tests"] = ["Hamgam.Fulfillment", "Hamgam.Application"]
        };

    private static readonly string[] OwnerModuleDirectories =
    [
        "Fulfillment",
        "Inventory",
        "Party",
        "Product",
        "Sales"
    ];

    [Fact]
    public void Solution_contains_the_expected_projects_and_unique_existing_files()
    {
        var root = FindRepositoryRoot();
        var projects = ReadSolutionProjects(root);

        Assert.Equal(ExpectedProjectPaths.Count, projects.Count);
        Assert.Equal(
            ExpectedProjectPaths.Keys.OrderBy(name => name, StringComparer.Ordinal),
            projects.Select(project => project.Name).OrderBy(name => name, StringComparer.Ordinal));
        Assert.Equal(projects.Count, projects.Select(project => project.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(projects.Count, projects.Select(project => project.Guid).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(projects.Count, projects.Select(project => project.FullPath).Distinct(PathComparer).Count());

        foreach (var project in projects)
        {
            var expectedPath = GetFullPath(root, ExpectedProjectPaths[project.Name]);
            Assert.True(
                PathComparer.Equals(expectedPath, project.FullPath),
                $"Solution project '{project.Name}' must use its approved relative project path.");
            Assert.True(
                File.Exists(project.FullPath),
                $"Solution project '{project.Name}' references missing project file '{project.RelativePath}'.");
        }
    }

    [Fact]
    public void Project_references_match_the_approved_dependency_graph()
    {
        var graph = ReadProjectGraph(FindRepositoryRoot());

        foreach (var (projectName, expectedTargets) in ExpectedDependencies)
        {
            var actualTargets = graph[projectName].OrderBy(name => name, StringComparer.Ordinal);
            Assert.Equal(
                expectedTargets.OrderBy(name => name, StringComparer.Ordinal),
                actualTargets);
        }
    }

    [Fact]
    public void Project_reference_graph_has_no_cycles()
    {
        var graph = ReadProjectGraph(FindRepositoryRoot());
        var states = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new List<string>();

        void Visit(string projectName)
        {
            if (states.TryGetValue(projectName, out var state))
            {
                if (state == 1)
                {
                    var cycleStart = stack.IndexOf(projectName);
                    var cycle = stack.Skip(cycleStart).Append(projectName);
                    Assert.Fail($"Project-reference cycle detected: {string.Join(" -> ", cycle)}.");
                }

                return;
            }

            states[projectName] = 1;
            stack.Add(projectName);
            foreach (var dependency in graph[projectName])
            {
                Visit(dependency);
            }

            stack.RemoveAt(stack.Count - 1);
            states[projectName] = 2;
        }

        foreach (var projectName in graph.Keys)
        {
            Visit(projectName);
        }
    }

    [Fact]
    public void Modules_layout_contains_only_the_five_approved_owner_modules_and_projects()
    {
        var root = FindRepositoryRoot();
        var modulesRoot = Path.Combine(root, "src", "Modules");
        var actualDirectories = Directory.GetDirectories(modulesRoot)
            .Select(path => Path.GetFileName(path)!)
            .OrderBy(name => name, StringComparer.Ordinal);

        Assert.Equal(OwnerModuleDirectories.OrderBy(name => name, StringComparer.Ordinal), actualDirectories);

        var expectedModuleProjects = ExpectedProjectPaths
            .Where(pair => pair.Key is "Hamgam.Party" or "Hamgam.Product" or "Hamgam.Sales" or "Hamgam.Fulfillment" or "Hamgam.Inventory")
            .Select(pair => GetFullPath(root, pair.Value))
            .ToHashSet(PathComparer);
        var actualModuleProjects = Directory.GetFiles(modulesRoot, "*.csproj", SearchOption.AllDirectories)
            .Select(path => Path.GetFullPath(path))
            .ToHashSet(PathComparer);

        Assert.True(
            expectedModuleProjects.SetEquals(actualModuleProjects),
            "The Modules layout must contain exactly the five approved owner projects and no additional project files.");
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "HamgamERP.sln"))
                && File.Exists(Path.Combine(directory.FullName, "Directory.Build.props"))
                && File.Exists(Path.Combine(directory.FullName, "Directory.Packages.props"))
                && File.Exists(Path.Combine(directory.FullName, "src", "Foundation", "Hamgam.Foundation.Contracts", "Hamgam.Foundation.Contracts.csproj")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException(
            "Could not locate the repository root from the test execution directory and expected repository markers.");
    }

    private static List<SolutionProject> ReadSolutionProjects(string root)
    {
        var solutionPath = Path.Combine(root, "HamgamERP.sln");
        var solutionText = File.ReadAllText(solutionPath);
        var pattern = new Regex(
            "^Project\\(\"(?<type>[^\"]+)\"\\)\\s*=\\s*\"(?<name>[^\"]+)\"\\s*,\\s*\"(?<path>[^\"]+)\"\\s*,\\s*\"(?<guid>[^\"]+)\"\\s*$",
            RegexOptions.Multiline | RegexOptions.CultureInvariant);
        var declarationPattern = new Regex(
            "^\\s*Project\\s*\\(",
            RegexOptions.CultureInvariant);
        var projects = new List<SolutionProject>();
        var lines = solutionText.Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            if (!declarationPattern.IsMatch(line))
            {
                continue;
            }

            var match = pattern.Match(line);
            Assert.True(
                match.Success,
                $"Malformed or unsupported solution project declaration on line {index + 1}.");

            var relativePath = match.Groups["path"].Value;
            projects.Add(new SolutionProject(
                match.Groups["name"].Value,
                relativePath,
                match.Groups["guid"].Value.Trim('{', '}'),
                GetFullPath(root, relativePath)));
        }

        Assert.Equal(11, projects.Count);
        Assert.Equal(projects.Count, projects.Select(project => project.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(projects.Count, projects.Select(project => project.Guid).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(projects.Count, projects.Select(project => project.FullPath).Distinct(PathComparer).Count());
        Assert.Equal(
            ExpectedProjectPaths.Keys.OrderBy(name => name, StringComparer.Ordinal),
            projects.Select(project => project.Name).OrderBy(name => name, StringComparer.Ordinal));

        foreach (var project in projects)
        {
            Assert.True(
                ExpectedProjectPaths.TryGetValue(project.Name, out var expectedRelativePath),
                $"Solution contains unexpected project identity '{project.Name}'.");
            Assert.True(
                PathComparer.Equals(project.FullPath, GetFullPath(root, expectedRelativePath!)),
                $"Solution project '{project.Name}' has an unexpected project path.");
            Assert.True(
                File.Exists(project.FullPath),
                $"Solution project '{project.Name}' references missing project file '{project.RelativePath}'.");
        }

        return projects;
    }

    private static Dictionary<string, HashSet<string>> ReadProjectGraph(string root)
    {
        var projects = ReadSolutionProjects(root);
        var projectsByPath = projects.ToDictionary(project => project.FullPath, PathComparer);
        var graph = projects.ToDictionary(
            project => project.Name,
            _ => new HashSet<string>(StringComparer.Ordinal),
            StringComparer.Ordinal);

        foreach (var project in projects)
        {
            var document = LoadProjectDocument(project);
            EnsureStaticReferenceSources(root, project, document);

            foreach (var reference in document.Descendants().Where(element => element.Name.LocalName == "ProjectReference"))
            {
                var isConditional = reference.AncestorsAndSelf()
                    .Any(element => element.Attribute("Condition") is not null);
                Assert.True(
                    !isConditional,
                    $"Project '{project.Name}' has a conditional ProjectReference; make it unconditional or add an evaluated-graph check.");
                Assert.True(
                    reference.Attribute("Update") is null && reference.Attribute("Remove") is null,
                    $"Project '{project.Name}' uses ProjectReference Update/Remove metadata that this source graph check cannot evaluate.");

                var include = (string?)reference.Attribute("Include");
                Assert.True(
                    !string.IsNullOrWhiteSpace(include)
                    && !Path.IsPathRooted(include)
                    && !include.Contains("$", StringComparison.Ordinal)
                    && !include.Contains("*", StringComparison.Ordinal)
                    && !include.Contains("?", StringComparison.Ordinal)
                    && !include.Contains(';'),
                    $"Project '{project.Name}' has a non-literal ProjectReference Include; use a single relative project path or add an evaluated-graph check.");

                var targetPath = GetFullPath(Path.GetDirectoryName(project.FullPath)!, include!);
                Assert.True(
                    File.Exists(targetPath),
                    $"Project '{project.Name}' references missing project file '{include}'.");
                Assert.True(
                    projectsByPath.TryGetValue(targetPath, out var target),
                    $"Project '{project.Name}' references '{include}', which is not registered in HamgamERP.sln.");
                Assert.True(
                    graph[project.Name].Add(target!.Name),
                    $"Project '{project.Name}' references '{target!.Name}' more than once.");
            }
        }

        return graph;
    }

    // This reads literal project metadata only. It does not prove all conditional/imported MSBuild references,
    // contract-only source usage, runtime behavior, domain invariants, cross-module persistence isolation,
    // or exclusive shared-state ownership.
    private static void EnsureStaticReferenceSources(string root, SolutionProject project, XDocument projectDocument)
    {
        Assert.True(
            !projectDocument.Descendants().Any(element => element.Name.LocalName == "Import"),
            $"Project '{project.Name}' contains an explicit Import; inspect the imported graph before relying on this source-only check.");

        Assert.True(
            !projectDocument.Descendants().Any(element => element.Name.LocalName == "Reference"),
            $"Project '{project.Name}' contains an assembly Reference that the project graph cannot inspect.");
        Assert.True(
            !projectDocument.Descendants().Any(element => element.Name.LocalName == "Compile" && element.Attribute("Include") is not null),
            $"Project '{project.Name}' explicitly includes source files that the project graph cannot inspect.");

        var projectDirectory = new DirectoryInfo(Path.GetDirectoryName(project.FullPath)!);
        var rootPath = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (var directory = projectDirectory; directory is not null; directory = directory.Parent)
        {
            foreach (var fileName in new[] { "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props" })
            {
                var metadataPath = Path.Combine(directory.FullName, fileName);
                if (!File.Exists(metadataPath))
                {
                    continue;
                }

                var metadata = LoadXml(metadataPath, project.Name, fileName);
                Assert.True(
                    !metadata.Descendants().Any(element => element.Name.LocalName == "Import"),
                    $"Project '{project.Name}' has an explicit import in '{fileName}'; inspect imported reference metadata first.");
                Assert.True(
                    !metadata.Descendants().Any(element => element.Name.LocalName == "ProjectReference"),
                    $"Project '{project.Name}' may receive imported ProjectReference items from '{fileName}'; update the static graph check before relying on it.");
                Assert.True(
                    !metadata.Descendants().Any(element => element.Name.LocalName == "Reference"),
                    $"Project '{project.Name}' may receive assembly Reference items from '{fileName}'; inspect them before relying on the project graph.");
                Assert.True(
                    !metadata.Descendants().Any(element => element.Name.LocalName == "Compile" && element.Attribute("Include") is not null),
                    $"Project '{project.Name}' may receive included source files from '{fileName}'; inspect them before relying on the project graph.");
            }

            if (PathComparer.Equals(directory.FullName.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar), rootPath))
            {
                break;
            }
        }

        // The repository has no root Directory.Build.targets; a parent-level file could otherwise add references.
        if (!File.Exists(Path.Combine(root, "Directory.Build.targets")))
        {
            for (var parent = Directory.GetParent(rootPath); parent is not null; parent = parent.Parent)
            {
                Assert.True(
                    !File.Exists(Path.Combine(parent.FullName, "Directory.Build.targets")),
                    $"A parent-level Directory.Build.targets may alter project '{project.Name}' references; inspect it before relying on the static graph.");
            }
        }
    }

    private static XDocument LoadProjectDocument(SolutionProject project) =>
        LoadXml(project.FullPath, project.Name, project.RelativePath);

    private static XDocument LoadXml(string path, string projectName, string displayName)
    {
        try
        {
            return XDocument.Load(path, LoadOptions.None);
        }
        catch (XmlException exception)
        {
            Assert.Fail($"Project metadata for '{projectName}' in '{displayName}' is not well-formed XML ({exception.GetType().Name}).");
            throw;
        }
    }

    private static string GetFullPath(string baseDirectory, string relativePath)
    {
        var normalizedPath = relativePath
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);
        return Path.GetFullPath(Path.Combine(baseDirectory, normalizedPath));
    }

    private sealed record SolutionProject(string Name, string RelativePath, string Guid, string FullPath);
}
