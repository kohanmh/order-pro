using System.Reflection;
using Microsoft.EntityFrameworkCore;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.Pricing.Infrastructure.Database;

namespace OrderPro.Modules.Pricing.ArchitectureTests.Layers;

public sealed class PricingPersistenceBoundaryTests
{
    [Fact]
    public void Context_uses_shared_base_without_explicit_sets_and_maps_only_unified_messaging()
    {
        Assert.Equal(typeof(ModuleDbContext), typeof(PricingDbContext).BaseType);
        Assert.DoesNotContain(typeof(PricingDbContext).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly),
            property => property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));
        using var context = new PricingDbContext(new DbContextOptionsBuilder<PricingDbContext>()
            .UseSqlServer("Server=unused;Database=fixture;Integrated Security=true").Options);
        string?[] tables = [.. context.Model.GetEntityTypes().Select(entity => entity.GetTableName())];
        Assert.Contains("InboxMessages", tables);
        Assert.Contains("OutboxMessages", tables);
        Assert.Contains("IdempotencyRecords", tables);
        Assert.DoesNotContain("MutationReceipts", tables);
        Assert.DoesNotContain("OutboxMessageConsumers", tables);
    }

    [Fact]
    public void Repositories_use_shared_generic_command_boundary()
    {
        Type[] repositories = [.. typeof(PricingDbContext).Assembly.GetTypes().Where(type => type.BaseType?.IsGenericType == true
            && type.BaseType.GetGenericTypeDefinition() == typeof(GenericCommandRepository<,,>))];
        Assert.Equal(6, repositories.Length);
    }

    [Fact]
    public void Spatial_validation_accepts_builtin_geometry_but_not_foreign_schema_or_writes()
    {
        ReadOnlySqlValidator.Validate("SELECT geometry::STGeomFromText(@wkt,4326).STIntersection(geometry::Point(@x,@y,4326)).STArea() FROM [pricing].[VendorBranches]", "pricing");
        Assert.Throws<InvalidOperationException>(() => ReadOnlySqlValidator.Validate("SELECT geometry::STGeomFromText((SELECT Wkt FROM [other].[Shapes]),4326).STArea()", "pricing"));
        Assert.Throws<InvalidOperationException>(() => ReadOnlySqlValidator.Validate("SELECT other.geometry::STGeomFromText(@wkt,4326).STArea()", "pricing"));
        Assert.Throws<InvalidOperationException>(() => ReadOnlySqlValidator.Validate("SELECT geometry::Point(@x,@y,4326).STArea(); DELETE FROM [pricing].[VendorBranches]", "pricing"));
    }

    [Fact]
    public void Query_repositories_use_shared_typed_dapper_executor()
    {
        Type[] repositories = [.. typeof(PricingDbContext).Assembly.GetTypes().Where(type => !type.IsAbstract
            && typeof(OrderPro.BuildingBlocks.Application.Data.IQueryRepository).IsAssignableFrom(type))];
        Assert.Equal(5, repositories.Length);
        Assert.All(repositories, repository => Assert.Contains(repository.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .SelectMany(constructor => constructor.GetParameters()), parameter => parameter.ParameterType.IsGenericType
                && parameter.ParameterType.GetGenericTypeDefinition() == typeof(IDapperQueryExecutor<>)
                && parameter.ParameterType.GetGenericArguments()[0].Name == "PricingQueryModule"));
    }
}