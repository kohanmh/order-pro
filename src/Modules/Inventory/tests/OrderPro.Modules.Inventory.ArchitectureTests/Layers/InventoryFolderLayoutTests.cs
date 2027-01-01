using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.Modules.Inventory.ArchitectureTests.Abstractions;

namespace OrderPro.Modules.Inventory.ArchitectureTests.Layers;

public sealed class InventoryFolderLayoutTests : BaseTest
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
        string module = Path.Combine(root.FullName, "src", "Modules", "Inventory", "src");
        string infrastructure = Path.Combine(module, "OrderPro.Modules.Inventory.Infrastructure");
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
        foreach (Type configuration in InfrastructureAssembly.GetTypes().Where(type => type.GetInterfaces().Any(contract =>
                     contract.IsGenericType && contract.GetGenericTypeDefinition().FullName == "Microsoft.EntityFrameworkCore.IEntityTypeConfiguration`1")))
        {
            string source = Assert.Single(Directory.EnumerateFiles(infrastructure, configuration.Name + ".cs", SearchOption.AllDirectories));
            Assert.Equal("Configurations", Path.GetFileName(Path.GetDirectoryName(source)));
            string owner = Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(source)));
            Assert.NotEqual("Inventory", owner);
            Assert.EndsWith($".{owner}.Configurations", configuration.Namespace, StringComparison.Ordinal);
        }
        Assert.True(File.Exists(Path.Combine(infrastructure, "Composition", "InventoryInfrastructure.cs")));
        Assert.True(File.Exists(Path.Combine(infrastructure, "Database", "Queries", "InventoryQueryModule.cs")));
        string presentation = Path.Combine(module, "OrderPro.Modules.Inventory.Presentation");
        Assert.True(File.Exists(Path.Combine(presentation, "Authorization", "Permissions.cs")));
        Assert.False(File.Exists(Path.Combine(presentation, "Composition", "AssemblyReference.cs")));
        string contracts = Path.Combine(module, "OrderPro.Modules.Inventory.PublicApi");
        Assert.Empty(Directory.GetFiles(contracts, "*.cs", SearchOption.TopDirectoryOnly));
        Assert.True(Directory.Exists(Path.Combine(module, "OrderPro.Modules.Inventory.Bootstrapper")));
    }
}