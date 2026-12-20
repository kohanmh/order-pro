using System.Reflection;
using System.Text.RegularExpressions;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Customers.ArchitectureTests.Abstractions;
using OrderPro.Modules.Customers.Infrastructure;

namespace OrderPro.Modules.Customers.ArchitectureTests.Application;

public sealed class CustomerQueryPersistenceTests : BaseTest
{
    [Fact]
    public void Query_handlers_have_no_direct_database_dependencies()
    {
        TypeInfo[] handlers = [.. ApplicationAssembly.DefinedTypes.Where(type => !type.IsAbstract
            && type.ImplementedInterfaces.Any(contract => contract.IsGenericType
                && contract.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)))];
        Assert.True(handlers.Length >= 53);
        string names = string.Join("|", handlers.Select(type => Regex.Escape(type.Name)));
        Types.InAssembly(ApplicationAssembly).That().HaveNameMatching($"^({names})$")
            .Should().NotHaveDependencyOnAny("Dapper", "System.Data.Common", "Microsoft.Data.SqlClient",
                "Microsoft.EntityFrameworkCore", typeof(IDbConnectionFactory).FullName!)
            .GetResult().ShouldBeSuccessful();
    }

    [Fact]
    public void Application_has_no_persistence_implementation_dependencies()
    {
        Types.InAssembly(ApplicationAssembly).Should()
            .NotHaveDependencyOnAny("Dapper", "System.Data.Common", "Microsoft.Data.SqlClient",
                "Microsoft.EntityFrameworkCore", "OrderPro.Modules.Customers.Infrastructure",
                "OrderPro.BuildingBlocks.Infrastructure", typeof(IDbConnectionFactory).FullName!)
            .GetResult().ShouldBeSuccessful();
    }

    [Fact]
    public void Query_repositories_use_the_module_executor()
    {
        TypeInfo[] repositories = [.. InfrastructureAssembly.DefinedTypes.Where(type => type.IsClass && !type.IsAbstract
            && (type.Name.EndsWith("QueryRepository", StringComparison.Ordinal)
                || typeof(IQueryRepository).IsAssignableFrom(type)))];

        Assert.NotEmpty(repositories);
        foreach (TypeInfo repository in repositories)
        {
            Assert.EndsWith("QueryRepository", repository.Name, StringComparison.Ordinal);
            Assert.True(typeof(IQueryRepository).IsAssignableFrom(repository), repository.FullName);
            ConstructorInfo constructor = Assert.Single(repository.DeclaredConstructors);
            Assert.Contains(constructor.GetParameters(),
                parameter => parameter.ParameterType == typeof(IDapperQueryExecutor<CustomersQueryModule>));
        }

        string names = string.Join("|", repositories.Select(type => Regex.Escape(type.Name)));
        Types.InAssembly(InfrastructureAssembly).That().HaveNameMatching($"^({names})$")
            .Should().NotHaveDependencyOnAny("Dapper", "System.Data.Common", "Microsoft.Data.SqlClient",
                typeof(IDbConnectionFactory).FullName!)
            .GetResult().ShouldBeSuccessful();
    }
}
