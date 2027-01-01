using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.MarketingIntel.Bootstrapper;
using OrderPro.Modules.MarketingIntel.Domain.Audit;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;
using OrderPro.Modules.MarketingIntel.Domain.Rfm;
using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database;
using OrderPro.Modules.MarketingIntel.Infrastructure.Database.Queries;

namespace OrderPro.Modules.MarketingIntel.ArchitectureTests.Persistence;

public sealed class PersistenceArchitectureTests
{
    [Fact]
    public void Current_model_maps_the_twenty_business_types_to_existing_guid_keys()
    {
        using var context = new MarketingIntelDbContext(new DbContextOptionsBuilder<MarketingIntelDbContext>()
            .UseSqlServer("Server=127.0.0.1,1;Database=MetadataOnly;Integrated Security=True").Options);
        HashSet<Type> nonRoots = [typeof(IntelAuditLog), typeof(CustomerRfm), typeof(SegmentMembership), typeof(CampaignAssignment)];
        Microsoft.EntityFrameworkCore.Metadata.IEntityType[] entities = context.Model.GetEntityTypes().Where(type => type.ClrType.Assembly == typeof(IntelCampaign).Assembly).ToArray();
        Assert.Equal(20, entities.Length);
        foreach (Microsoft.EntityFrameworkCore.Metadata.IEntityType entity in entities)
        {
            Assert.Equal("marketingintel", entity.GetSchema());
            Assert.Equal(nameof(Entity<Guid>.Id), Assert.Single(entity.FindPrimaryKey()!.Properties).Name);
            Assert.Equal(typeof(Guid), Assert.Single(entity.FindPrimaryKey()!.Properties).ClrType);
            Assert.Equal(nonRoots.Contains(entity.ClrType) ? typeof(Entity<Guid>) : typeof(AggregateRoot<Guid>), entity.ClrType.BaseType);
        }
        Assert.Empty(typeof(MarketingIntelDbContext).GetProperties(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic));
        Assert.True(typeof(MarketingIntelDbContext).IsSubclassOf(typeof(ModuleDbContext)));
    }

    [Fact]
    public void Command_and_read_adapters_use_their_module_owned_contracts_and_shared_contexts()
    {
        Assembly infrastructure = typeof(MarketingIntelDbContext).Assembly;
        var application = System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Application");
        Type[] commandRepositories = [.. infrastructure.GetTypes().Where(type => type.Name.EndsWith("CommandRepository", StringComparison.Ordinal))];
        Assert.Equal(20, commandRepositories.Length);
        foreach (Type implementation in commandRepositories)
        {
            Type parent = implementation.BaseType!;
            Assert.Equal(typeof(GenericCommandRepository<,,>), parent.GetGenericTypeDefinition());
            Assert.Equal(typeof(MarketingIntelDbContext), parent.GenericTypeArguments[2]);
            Assert.Equal(typeof(CommandRepositoryContext<MarketingIntelDbContext>), Assert.Single(Assert.Single(implementation.GetConstructors()).GetParameters()).ParameterType);
            Assert.Contains(implementation.GetInterfaces(), contract => contract.Assembly == typeof(IntelCampaign).Assembly);
        }

        Type[] queryPorts = [.. application.GetTypes().Where(type => type.IsInterface && typeof(IQueryRepository).IsAssignableFrom(type))];
        Assert.Equal(21, queryPorts.Length);
        foreach (Type port in queryPorts)
        {
            Type implementation = Assert.Single(infrastructure.GetTypes(), type => type.IsClass && port.IsAssignableFrom(type));
            Assert.Equal(typeof(IDapperQueryExecutor<MarketingIntelQueryModule>), Assert.Single(Assert.Single(implementation.GetConstructors()).GetParameters()).ParameterType);
        }
    }

    [Fact]
    public void Bootstrapper_is_the_composition_edge_for_presentation_and_infrastructure()
    {
        Assembly bootstrapper = typeof(MarketingIntelModule).Assembly;
        Assembly infrastructure = typeof(MarketingIntelDbContext).Assembly;
        var presentation = System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Presentation");
        Assert.Contains(bootstrapper.GetReferencedAssemblies(), dependency => dependency.Name == infrastructure.GetName().Name);
        Assert.Contains(bootstrapper.GetCustomAttributes<AssemblyMetadataAttribute>(), attribute =>
            attribute.Key == "OrderPro.ModuleProject" && attribute.Value == presentation.GetName().Name);
        Assert.Same(presentation, ModuleAssemblyDiscovery.PresentationOf<MarketingIntelBootstrapper>());
        Assert.DoesNotContain(infrastructure.GetReferencedAssemblies(), dependency => dependency.Name == presentation.GetName().Name);
        Assert.DoesNotContain(presentation.GetReferencedAssemblies(), dependency => dependency.Name == infrastructure.GetName().Name);
    }

    [Fact]
    public void Every_persisted_type_has_its_generic_command_port_and_use_cases_do_not_depend_on_storage()
    {
        Assembly domain = typeof(IntelCampaign).Assembly;
        Type[] ports = [.. domain.GetTypes().Where(type => type.IsInterface && type.Name.EndsWith("CommandRepository", StringComparison.Ordinal))];
        Assert.Equal(20, ports.Length);
        Assert.All(ports, port => Assert.Contains(port.GetInterfaces(), parent => parent.IsGenericType && parent.GetGenericTypeDefinition().Name == "IGenericCommandRepository`2"));
        var application = System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Application");
        Assert.DoesNotContain(application.GetReferencedAssemblies(), dependency => dependency.Name is "Dapper" or "Microsoft.EntityFrameworkCore" or "Microsoft.Data.SqlClient");
        Assembly[] layers = [domain, application, typeof(MarketingIntelDbContext).Assembly, typeof(MarketingIntelModule).Assembly, System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Presentation")];
        foreach (Assembly layer in layers)
        {
            Assert.All(layer.GetReferencedAssemblies().Where(reference => reference.Name!.StartsWith("OrderPro.Modules.", StringComparison.Ordinal) && !reference.Name.StartsWith("OrderPro.Modules.MarketingIntel.", StringComparison.Ordinal)), reference => Assert.EndsWith(".PublicApi", reference.Name!));
        }
    }

    [Fact]
    public void Source_folders_follow_concepts_in_all_existing_layers()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx"))) { root = root.Parent; }
        Assert.NotNull(root);
        string module = Path.Combine(root.FullName, "src", "Modules", "MarketingIntel", "src");
        string Project(string name) => Path.Combine(module, "OrderPro.Modules.MarketingIntel." + name);
        Assert.True(File.Exists(Path.Combine(Project("Domain"), "Campaigns", "Aggregate", "IntelCampaign.cs")));
        Assert.True(File.Exists(Path.Combine(Project("Domain"), "Journeys", "Aggregate", "JourneyDefinition.cs")));
        Assert.True(File.Exists(Path.Combine(Project("Domain"), "Segments", "Aggregate", "SegmentDefinition.cs")));
        Assert.True(File.Exists(Path.Combine(Project("Application"), "Abstractions", "Data", "IUnitOfWork.cs")));
        Assert.True(File.Exists(Path.Combine(Project("Bootstrapper"), "MarketingIntelModule.cs")));
        string presentation = Project("Presentation");
        string[] endpoints = [.. Directory.EnumerateFiles(presentation, "*.cs", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(presentation, path))
            .Where(path => !path.StartsWith("bin" + Path.DirectorySeparatorChar, StringComparison.Ordinal) && !path.StartsWith("obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Where(path => File.ReadAllText(Path.Combine(presentation, path)).Contains(": IEndpoint", StringComparison.Ordinal))];
        Assert.True(endpoints.Length >= 180);
        Assert.All(endpoints, path => Assert.True(path.Contains("Commands" + Path.DirectorySeparatorChar, StringComparison.Ordinal) || path.Contains("Queries" + Path.DirectorySeparatorChar, StringComparison.Ordinal), path));
        Assert.True(File.Exists(Path.Combine(Project("Infrastructure"), "Composition", "DependencyInjection.cs")));
        Assert.True(File.Exists(Path.Combine(Project("PublicApi"), "Events", "IMarketingEventIntakeApi.cs")));
        Assert.True(File.Exists(Path.Combine(Project("PublicApi"), "Segments", "IMarketingSegmentAudienceApi.cs")));
    }
}
