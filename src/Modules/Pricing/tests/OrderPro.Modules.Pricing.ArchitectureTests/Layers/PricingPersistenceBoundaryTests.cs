using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Idempotency;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using OrderPro.Modules.Pricing.Application.Abstractions.Data;
using OrderPro.Modules.Pricing.Bootstrapper;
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

        IEntityType receipt = context.Model.FindEntityType(typeof(IdempotencyRecord))!;
        Assert.Equal(100, receipt.FindProperty(nameof(IdempotencyRecord.OperationName))!.GetMaxLength());
        Assert.Equal(160, receipt.FindProperty(nameof(IdempotencyRecord.ScopeKey))!.GetMaxLength());
        Assert.Equal(160, receipt.FindProperty(nameof(IdempotencyRecord.IdempotencyKey))!.GetMaxLength());
        Assert.Equal(64, receipt.FindProperty(nameof(IdempotencyRecord.Fingerprint))!.GetMaxLength());
        Assert.Equal(2000, receipt.FindProperty(nameof(IdempotencyRecord.Result))!.GetMaxLength());
    }

    [Fact]
    public void Commands_use_the_scoped_pricing_executor_and_no_raw_store()
    {
        Type[] handlers = [.. PricingModule.ApplicationAssembly.GetTypes().Where(type => type.GetInterfaces().Any(contract =>
            contract.IsGenericType && (contract.GetGenericTypeDefinition() == typeof(ICommandHandler<>)
                || contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>))))];
        Assert.Equal(17, handlers.Length);
        Type[] dependencies = [.. handlers.SelectMany(type => type.GetConstructors())
            .SelectMany(constructor => constructor.GetParameters()).Select(parameter => parameter.ParameterType)];
        Assert.Equal(12, dependencies.Count(type => type == typeof(IBusinessIdempotency<PricingWriteModule>)));
        Assert.DoesNotContain(dependencies, type => type.IsGenericType
            && type.GetGenericTypeDefinition() == typeof(IBusinessIdempotencyStore<>));

        using var configuration = new ConfigurationManager
        {
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=test_writer;Password=unused",
            ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=test_reader;Password=unused"
        };
        IServiceCollection services = new ServiceCollection().AddPricingModule(configuration);
        ServiceDescriptor executor = Assert.Single(services, item => item.ServiceType == typeof(IBusinessIdempotency<PricingWriteModule>));
        Assert.Equal(ServiceLifetime.Scoped, executor.Lifetime);
        Assert.Equal(typeof(GenericBusinessIdempotency<PricingWriteModule>), executor.ImplementationType);
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, item => item.ServiceType == typeof(IIdempotencyPolicy<PricingWriteModule>)).Lifetime);
        Assert.Equal(ServiceLifetime.Scoped, Assert.Single(services, item => item.ServiceType == typeof(IBusinessIdempotencyStore<PricingWriteModule>)).Lifetime);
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
