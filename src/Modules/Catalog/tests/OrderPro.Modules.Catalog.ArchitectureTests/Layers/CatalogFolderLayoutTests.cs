using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Catalog.ArchitectureTests.Abstractions;

namespace OrderPro.Modules.Catalog.ArchitectureTests.Layers;

public sealed class CatalogFolderLayoutTests : BaseTest
{
    [Fact]
    public void Repositories_and_public_contracts_follow_layer_folders()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx")))
        {
            root = root.Parent;
        }
        Assert.NotNull(root);
        string module = Path.Combine(root.FullName, "src", "Modules", "Catalog", "src");
        string infrastructure = Path.Combine(module, "OrderPro.Modules.Catalog.Infrastructure");
        foreach (Type repository in InfrastructureAssembly.GetTypes().Where(type => !type.IsAbstract))
        {
            string? expected = null;
            if (repository.BaseType?.IsGenericType == true && repository.BaseType.GetGenericTypeDefinition() == typeof(GenericCommandRepository<,,>))
            {
                expected = "Commands";
            }
            else if (typeof(IQueryRepository).IsAssignableFrom(repository))
            {
                expected = "Queries";
            }
            if (expected is not null)
            {
                string source = Assert.Single(Directory.EnumerateFiles(infrastructure, repository.Name + ".cs", SearchOption.AllDirectories));
                Assert.Equal(expected, Path.GetFileName(Path.GetDirectoryName(source)));
            }
        }
        Assert.True(File.Exists(Path.Combine(infrastructure, "Composition", "CatalogInfrastructure.cs")));
        Assert.True(File.Exists(Path.Combine(infrastructure, "Database", "Queries", "CatalogQueryModule.cs")));
        string presentation = Path.Combine(module, "OrderPro.Modules.Catalog.Presentation");
        Assert.True(File.Exists(Path.Combine(presentation, "Authorization", "Permissions.cs")));
        Assert.False(File.Exists(Path.Combine(presentation, "Composition", "AssemblyReference.cs")));
        string contracts = Path.Combine(module, "OrderPro.Modules.Catalog.PublicApi");
        Assert.Empty(Directory.GetFiles(contracts, "*.cs", SearchOption.TopDirectoryOnly));
        Assert.True(Directory.Exists(Path.Combine(module, "OrderPro.Modules.Catalog.Bootstrapper")));
    }
}