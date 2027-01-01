using System.Text.Json;
using System.Xml.Linq;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class DapperLayerDependencyTests
{
    [Fact]
    public void Application_projects_do_not_resolve_Dapper_even_transitively()
    {
        string root = RepositoryRoot();
        string buildingBlocks = Path.Combine(root, "src", "BuildingBlocks", "OrderPro.BuildingBlocks.Application");
        Assert.DoesNotContain(ReadLibraries(buildingBlocks), IsDapper);
        string[] applications = ModuleProjects(root, "Application");
        Assert.Equal(14, applications.Length);
        foreach (string application in applications)
        {
            Assert.DoesNotContain(ReadLibraries(application), IsDapper);
        }
    }

    [Fact]
    public void Shared_infrastructure_owns_the_original_Dapper_package_and_all_module_adapters_resolve_it()
    {
        string root = RepositoryRoot();
        string buildingBlocks = Path.Combine(root, "src", "BuildingBlocks", "OrderPro.BuildingBlocks.Infrastructure");
        var project = XDocument.Load(Path.Combine(buildingBlocks, "OrderPro.BuildingBlocks.Infrastructure.csproj"));
        Assert.Single(project.Descendants("PackageReference"), element => (string?)element.Attribute("Include") == "Dapper");
        var packages = XDocument.Load(Path.Combine(root, "Directory.Packages.props"));
        XElement package = Assert.Single(packages.Descendants("PackageVersion"), element => (string?)element.Attribute("Include") == "Dapper");
        string expected = "Dapper/" + (string?)package.Attribute("Version");
        Assert.Equal(expected, Assert.Single(ReadLibraries(buildingBlocks), IsDapper));

        string[] infrastructure = ModuleProjects(root, "Infrastructure");
        Assert.Equal(14, infrastructure.Length);
        foreach (string adapter in infrastructure)
        {
            Assert.Equal(expected, Assert.Single(ReadLibraries(adapter), IsDapper));
        }
    }

    private static bool IsDapper(string library) => library.StartsWith("Dapper/", StringComparison.OrdinalIgnoreCase);

    private static string[] ReadLibraries(string projectDirectory)
    {
        string assets = Path.Combine(projectDirectory, "obj", "project.assets.json");
        Assert.True(File.Exists(assets), $"Restore the production project before verifying its dependency graph: {projectDirectory}");
        using var document = JsonDocument.Parse(File.ReadAllText(assets));
        return [.. document.RootElement.GetProperty("libraries").EnumerateObject().Select(property => property.Name)];
    }

    private static string[] ModuleProjects(string root, string layer) =>
        [.. Directory.EnumerateDirectories(Path.Combine(root, "src", "Modules"))
            .Select(module => Path.Combine(module, "src", $"OrderPro.Modules.{Path.GetFileName(module)}.{layer}"))
            .Where(project => Directory.Exists(project))];

    private static string RepositoryRoot()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        return root.FullName;
    }
}
