using System.Text.RegularExpressions;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Customers.ArchitectureTests.Abstractions;

namespace OrderPro.Modules.Customers.ArchitectureTests.Application;

public sealed class CustomerReadPersistenceTests : BaseTest
{
    [Theory]
    [InlineData("GetCustomerQueryHandler")]
    [InlineData("GetAccessibleCustomersQueryHandler")]
    [InlineData("GetCustomersQueryHandler")]
    [InlineData("SearchCustomersQueryHandler")]
    public void Migrated_handlers_have_no_SQL_dependencies(string handler)
    {
        Type type = Assert.Single(ApplicationAssembly.DefinedTypes, candidate => candidate.Name == handler);
        Types.InAssembly(ApplicationAssembly).That().ResideInNamespaceMatching($"^{Regex.Escape(type.Namespace!)}$")
            .Should().NotHaveDependencyOnAny("Dapper", "System.Data", "Microsoft.Data.SqlClient",
                "Microsoft.EntityFrameworkCore", typeof(IDbConnectionFactory).FullName!)
            .GetResult().ShouldBeSuccessful();
    }

    [Fact]
    public void Read_repository_executions_go_through_the_shared_executor()
    {
        Assert.Contains(InfrastructureAssembly.DefinedTypes, type => type.Name == "CustomerReadRepository");
        Types.InAssembly(InfrastructureAssembly).That().HaveNameMatching("^CustomerReadRepository$")
            .Should().NotHaveDependencyOnAny("Dapper", "System.Data", "Microsoft.Data.SqlClient",
                typeof(IDbConnectionFactory).FullName!)
            .GetResult().ShouldBeSuccessful();
    }
}
