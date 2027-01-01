using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.SalesAi.Application.Abstractions.Data;
using OrderPro.Modules.SalesAi.Bootstrapper;
using OrderPro.Modules.SalesAi.Domain.Policies;
using OrderPro.Modules.SalesAi.Infrastructure.Database;
using OrderPro.Modules.SalesAi.Infrastructure.Database.Queries;

namespace OrderPro.Modules.SalesAi.ArchitectureTests.Persistence;

public sealed class SalesAiArchitectureTests
{
    [Fact]
    public void All_seven_domain_types_and_command_ports_share_the_generic_model()
    {
        Type[] entities = typeof(SalesPolicy).Assembly.GetTypes().Where(t => t.IsClass && !t.IsAbstract && typeof(Entity<Guid>).IsAssignableFrom(t)).ToArray();
        Assert.Equal(7, entities.Length);
        Assert.Equal(5, entities.Count(t => typeof(AggregateRoot<Guid>).IsAssignableFrom(t)));
        Assembly infrastructure = typeof(SalesAiDbContext).Assembly;
        foreach (Type entity in entities)
        {
            Type genericPort = typeof(IGenericCommandRepository<,>).MakeGenericType(entity, typeof(Guid));
            Type port = Assert.Single(typeof(SalesPolicy).Assembly.GetTypes(), t => t.IsInterface && genericPort.IsAssignableFrom(t));
            Type implementation = Assert.Single(infrastructure.GetTypes(), t => t.IsClass && !t.IsAbstract && port.IsAssignableFrom(t));
            Assert.Equal(typeof(GenericCommandRepository<,,>).MakeGenericType(entity, typeof(Guid), typeof(SalesAiDbContext)), implementation.BaseType);
            Assert.Equal(typeof(CommandRepositoryContext<SalesAiDbContext>), Assert.Single(Assert.Single(implementation.GetConstructors()).GetParameters()).ParameterType);
        }
    }

    [Fact]
    public void Context_and_bootstrapper_own_shared_persistence_and_no_infrastructure_presentation_dependency()
    {
        Assert.Equal(typeof(ModuleDbContext), typeof(SalesAiDbContext).BaseType);
        Assert.DoesNotContain(typeof(SalesAiDbContext).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly),
            p => p.PropertyType.IsGenericType && p.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));
        Type unit = Assert.Single(typeof(SalesAiDbContext).Assembly.GetTypes(), t => t.IsClass && typeof(IUnitOfWork).IsAssignableFrom(t));
        Assert.Equal(typeof(EfUnitOfWork<SalesAiDbContext>), unit.BaseType);
        Assert.DoesNotContain(typeof(SalesAiDbContext).Assembly.GetReferencedAssemblies(), a => a.Name == "OrderPro.Modules.SalesAi.Presentation");
        Assert.NotEqual(typeof(SalesAiModule).Assembly, typeof(SalesAiDbContext).Assembly);
    }

    [Fact]
    public void All_eighteen_query_ports_use_shared_executor_and_application_has_no_sql()
    {
        var application = System.Reflection.Assembly.Load("OrderPro.Modules.SalesAi.Application");
        Type[] ports = application.GetTypes().Where(t => t.IsInterface && t.Name.EndsWith("QueryRepository", StringComparison.Ordinal)).ToArray();
        Assert.Equal(18, ports.Length);
        foreach (Type port in ports)
        {
            Type implementation = Assert.Single(typeof(SalesAiDbContext).Assembly.GetTypes(), t => t.IsClass && !t.IsAbstract && port.IsAssignableFrom(t));
            Assert.Contains(Assert.Single(implementation.GetConstructors()).GetParameters(),
                p => p.ParameterType == typeof(IDapperQueryExecutor<SalesAiQueryModule>));
        }
        Assert.DoesNotContain(application.GetReferencedAssemblies(), a => a.Name is "Dapper" or "Microsoft.EntityFrameworkCore" or "Microsoft.Data.SqlClient");
    }

    [Fact]
    public void All_active_presentation_endpoints_have_concept_and_command_query_folder()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "OrderPro.slnx"))) { directory = directory.Parent; }
        Assert.NotNull(directory);
        string root = Path.Combine(directory.FullName, "src", "Modules", "SalesAi", "src", "OrderPro.Modules.SalesAi.Presentation");
        string[] endpoints = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)
                && File.ReadAllText(p).Contains(": IEndpoint", StringComparison.Ordinal)).ToArray();
        Assert.True(endpoints.Length >= 60);
        Assert.All(endpoints, p => Assert.Matches(@"[\\/](Commands|Queries)[\\/](Admin|Mobile)[\\/]", p));
    }
}