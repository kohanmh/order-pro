using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Finance.Infrastructure.Database;

namespace OrderPro.Modules.Finance.ArchitectureTests.Layers;

public sealed class FinancePersistenceBoundaryTests
{
    [Fact]
    public void Finance_scopes_command_repositories_and_preserves_the_read_boundary_for_migrated_queries()
    {
        Assert.Equal(typeof(ModuleDbContext), typeof(FinanceDbContext).BaseType);
        Assert.DoesNotContain(typeof(FinanceDbContext).GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly),
            property => property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));

        Type[] infrastructureTypes = typeof(FinanceDbContext).Assembly.GetTypes();
        Assert.Equal(11, infrastructureTypes.Count(type => type.BaseType?.IsGenericType == true
            && type.BaseType.GetGenericTypeDefinition() == typeof(GenericCommandRepository<,,>)));

        Type[] queryRepositories = [.. infrastructureTypes.Where(type => type.IsClass && typeof(IQueryRepository).IsAssignableFrom(type))];
        Assert.Equal(16, queryRepositories.Length);
        Assert.All(queryRepositories, type =>
        {
            Type executor = Assert.Single(Assert.Single(type.GetConstructors()).GetParameters()).ParameterType;
            Assert.Equal(typeof(IDapperQueryExecutor<>), executor.GetGenericTypeDefinition());
            Assert.Equal("FinanceQueryModule", Assert.Single(executor.GetGenericArguments()).Name);
        });
    }
}
