using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Bootstrapper;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Infrastructure.Database;
using OrderPro.Modules.Assistant.Infrastructure.Database.Queries;

namespace OrderPro.Modules.Assistant.ArchitectureTests.Persistence;

public sealed class AssistantArchitectureTests
{
    [Fact]
    public void All_five_domain_types_and_command_ports_share_the_generic_model()
    {
        Type[] entities = typeof(Conversation).Assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract && typeof(Entity<Guid>).IsAssignableFrom(t)).ToArray();
        Assert.Equal(5, entities.Length);
        Assert.Equal(4, entities.Count(t => typeof(AggregateRoot<Guid>).IsAssignableFrom(t)));
        Assembly infrastructure = typeof(AssistantDbContext).Assembly;
        foreach (Type entity in entities)
        {
            Type genericPort = typeof(IGenericCommandRepository<,>).MakeGenericType(entity, typeof(Guid));
            Type port = Assert.Single(typeof(Conversation).Assembly.GetTypes(), t => t.IsInterface && genericPort.IsAssignableFrom(t));
            Type implementation = Assert.Single(infrastructure.GetTypes(), t => t.IsClass && !t.IsAbstract && port.IsAssignableFrom(t));
            Assert.Equal(typeof(GenericCommandRepository<,,>).MakeGenericType(entity, typeof(Guid), typeof(AssistantDbContext)), implementation.BaseType);
            Assert.Equal(typeof(CommandRepositoryContext<AssistantDbContext>), Assert.Single(Assert.Single(implementation.GetConstructors()).GetParameters()).ParameterType);
        }
    }

    [Fact]
    public void Context_and_bootstrapper_own_shared_persistence_and_no_infrastructure_presentation_dependency()
    {
        Assert.Equal(typeof(ModuleDbContext), typeof(AssistantDbContext).BaseType);
        Assert.DoesNotContain(typeof(AssistantDbContext).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly),
            p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));
        Type unit = Assert.Single(typeof(AssistantDbContext).Assembly.GetTypes(), t => t.IsClass && typeof(IUnitOfWork).IsAssignableFrom(t));
        Assert.Equal(typeof(EfUnitOfWork<AssistantDbContext>), unit.BaseType);
        Assert.DoesNotContain(typeof(AssistantDbContext).Assembly.GetReferencedAssemblies(), a => a.Name == "OrderPro.Modules.Assistant.Presentation");
        Assert.NotEqual(typeof(AssistantModule).Assembly, typeof(AssistantDbContext).Assembly);
    }

    [Fact]
    public void All_four_query_ports_use_shared_executor_and_application_has_no_sql()
    {
        var application = System.Reflection.Assembly.Load("OrderPro.Modules.Assistant.Application");
        Type[] ports = application.GetTypes().Where(t => t.IsInterface && t.Name.EndsWith("QueryRepository", StringComparison.Ordinal)).ToArray();
        Assert.Equal(4, ports.Length);
        foreach (Type port in ports)
        {
            Type implementation = Assert.Single(typeof(AssistantDbContext).Assembly.GetTypes(), t => t.IsClass && !t.IsAbstract && port.IsAssignableFrom(t));
            Assert.Contains(Assert.Single(implementation.GetConstructors()).GetParameters(),
                p => p.ParameterType == typeof(IDapperQueryExecutor<AssistantQueryModule>));
        }
        Assert.DoesNotContain(application.GetReferencedAssemblies(), a => a.Name is "Dapper" or "Microsoft.EntityFrameworkCore" or "Microsoft.Data.SqlClient");
    }

    [Fact]
    public void All_active_presentation_endpoints_have_concept_and_command_query_folder()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "OrderPro.slnx"))) { directory = directory.Parent; }
        Assert.NotNull(directory);
        string root = Path.Combine(directory.FullName, "src", "Modules", "Assistant", "src", "OrderPro.Modules.Assistant.Presentation");
        string[] endpoints = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                && File.ReadAllText(p).Contains(": IEndpoint", StringComparison.Ordinal)).ToArray();
        Assert.Equal(34, endpoints.Length);
        Assert.All(endpoints, p => Assert.Matches(@"[\\/](Commands|Queries)[\\/](Admin|Mobile|Customer)[\\/]", p));
    }
    [Fact]
    public void Internal_gateway_is_closed_and_only_external_llm_uses_http()
    {
        Assembly infrastructure = typeof(AssistantDbContext).Assembly;
        Type gateway = Assert.Single(infrastructure.GetTypes(), t => t.Name == "HttpAssistantGateway");
        Assert.DoesNotContain(Assert.Single(gateway.GetConstructors()).GetParameters(),
            p => p.ParameterType == typeof(IHttpClientFactory) || p.ParameterType == typeof(HttpClient));
        Assert.DoesNotContain(infrastructure.GetTypes(), t => t.Name is "AssistantRepository" or "AuthTokenHandler");
        Assert.DoesNotContain(typeof(Conversation).Assembly.GetTypes(), t => t.Name == "IAssistantRepository");
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "OrderPro.slnx"))) { directory = directory.Parent; }
        Assert.NotNull(directory);
        string root = Path.Combine(directory.FullName, "src", "Modules", "Assistant", "src", "OrderPro.Modules.Assistant.Infrastructure");
        string composition = File.ReadAllText(Path.Combine(root, "Composition", "DependencyInjection.cs"));
        Assert.Contains("AddHttpClient<IAssistantLlmClient, HttpAssistantLlmClient>", composition, StringComparison.Ordinal);
        Assert.DoesNotContain("RegisterPeerClient", composition, StringComparison.Ordinal);
        Assert.DoesNotContain("CreateClient(", File.ReadAllText(Path.Combine(root, "Integrations", "HttpAssistantGateway.cs")), StringComparison.Ordinal);
    }
}