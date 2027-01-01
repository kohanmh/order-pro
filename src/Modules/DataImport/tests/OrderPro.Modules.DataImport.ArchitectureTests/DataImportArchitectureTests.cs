using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.DataImport.Infrastructure.Apply;
using OrderPro.Modules.DataImport.Bootstrapper;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;
using OrderPro.Modules.DataImport.Infrastructure;
using OrderPro.Modules.DataImport.Infrastructure.Database;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;

namespace OrderPro.Modules.DataImport.ArchitectureTests;

public sealed class DataImportArchitectureTests
{
    [Fact]
    public void Etl_discovery_preserves_every_scoped_registration_and_dependency_order()
    {
        IServiceCollection services = new ServiceCollection();
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:WriteDatabase"] = "Server=localhost;Database=Unused;Integrated Security=true" }).Build();
        services.AddDataImportModule(configuration);
        services.AddDiscoveredEtlServices();

        AssertRegistrations(typeof(IEtlTableReader),
            ["ProductsEtlTableReader", "CategoriesEtlTableReader", "BrandsEtlTableReader", "ProductCategoriesEtlTableReader",
             "VendorProductsEtlTableReader", "VendorPricesEtlTableReader", "StoresEtlTableReader", "CustomersEtlTableReader", "StoreVendorBranchesEtlTableReader"]);
        AssertRegistrations(typeof(IImportEntityApplicator),
            ["BrandsImportApplicator", "CategoriesImportApplicator", "ProductsImportApplicator", "ProductCategoriesImportApplicator",
             "CustomersImportApplicator", "StoresImportApplicator", "StoreVendorBranchesImportApplicator"]);

        void AssertRegistrations(Type contract, string[] expected)
        {
            ServiceDescriptor[] registrations = services.Where(service => service.ServiceType == contract).ToArray();
            Assert.Equal(expected, registrations.Select(service => service.ImplementationType!.Name));
            Assert.All(registrations, service => Assert.Equal(ServiceLifetime.Scoped, service.Lifetime));
            Assert.Equal(contract.Assembly.DefinedTypes.Count(type => type.IsClass && !type.IsAbstract
                && !type.ContainsGenericParameters && contract.IsAssignableFrom(type)), registrations.Length);
        }
    }

    [Fact]
    public void Generic_domain_and_command_persistence_are_owned_by_the_module()
    {
        Assert.Equal(typeof(AggregateRoot<Guid>), typeof(ImportBatch).BaseType);
        Assert.Equal(typeof(Entity<long>), typeof(ImportRecord).BaseType);
        Assert.Equal(typeof(Entity<long>), typeof(SyncCheckpoint).BaseType);
        Assert.True(typeof(ModuleDbContext).IsAssignableFrom(typeof(DataImportDbContext)));
        Assert.DoesNotContain(typeof(DataImportDbContext).GetProperties(), property =>
            property.DeclaringType == typeof(DataImportDbContext) && property.PropertyType.IsGenericType
            && property.PropertyType.GetGenericTypeDefinition() == typeof(DbSet<>));
        Assert.True(typeof(EfUnitOfWork<DataImportDbContext>).IsAssignableFrom(typeof(DataImportUnitOfWork)));
        Type[] contracts = typeof(ImportBatch).Assembly.GetTypes().Where(type => type.IsInterface && type.Name.EndsWith("CommandRepository", StringComparison.Ordinal)).ToArray();
        Assert.Equal(3, contracts.Length);
        foreach (Type contract in contracts)
        {
            Assert.Contains(contract.GetInterfaces(), parent => parent.IsGenericType && parent.GetGenericTypeDefinition() == typeof(IGenericCommandRepository<,>));
            Type implementation = Assert.Single(typeof(DataImportInfrastructure).Assembly.GetTypes(), type => type.IsClass && !type.IsAbstract && contract.IsAssignableFrom(type));
            Assert.Equal(typeof(GenericCommandRepository<,,>), implementation.BaseType!.GetGenericTypeDefinition());
            Assert.Single(Assert.Single(implementation.GetConstructors()).GetParameters(), parameter => parameter.ParameterType == typeof(CommandRepositoryContext<DataImportDbContext>));
        }
    }

    [Fact]
    public void Every_external_source_reader_is_read_only_through_the_typed_shared_executor()
    {
        Type[] readers = typeof(DataImportInfrastructure).Assembly.GetTypes().Where(type => type.IsClass && !type.IsAbstract && typeof(IEtlTableReader).IsAssignableFrom(type)).ToArray();
        Assert.Equal(9, readers.Length);
        Assert.All(readers.Append(typeof(EtlPublicationBatchReader)), type =>
            Assert.Equal(typeof(IDapperQueryExecutor<DataImportSourceQueryModule>), Assert.Single(Assert.Single(type.GetConstructors()).GetParameters()).ParameterType));
        Assert.DoesNotContain(typeof(IUnitOfWork).Assembly.GetReferencedAssemblies(), reference =>
            reference.Name is "Dapper" or "Microsoft.EntityFrameworkCore" or "Microsoft.Data.SqlClient" or "System.Data.Common");
        Assert.DoesNotContain(typeof(DataImportInfrastructure).Assembly.GetReferencedAssemblies(), reference =>
            reference.Name?.StartsWith("OrderPro.Modules.", StringComparison.Ordinal) == true
            && !reference.Name.StartsWith("OrderPro.Modules.DataImport.", StringComparison.Ordinal)
            && !reference.Name.EndsWith(".PublicApi", StringComparison.Ordinal));
    }

    [Fact]
    public void Only_existing_headless_module_layers_and_native_idempotency_paths_are_present()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "OrderPro.slnx"))) { root = root.Parent; }
        Assert.NotNull(root);
        string src = Path.Combine(root.FullName, "src", "Modules", "DataImport", "src");
        string[] required = ["OrderPro.Modules.DataImport.Bootstrapper/Composition/DataImportModule.cs",
            "OrderPro.Modules.DataImport.Domain/ImportBatches/Aggregate/ImportBatch.cs",
            "OrderPro.Modules.DataImport.Infrastructure/ImportBatches/Commands/ImportBatchCommandRepository.cs",
            "OrderPro.Modules.DataImport.Infrastructure/ImportBatches/Configurations/ImportBatchConfiguration.cs",
            "OrderPro.Modules.DataImport.Infrastructure/Extract/Source/EtlPublicationBatchReader.cs"];
        Assert.All(required, relative => Assert.True(File.Exists(Path.Combine(src, relative)), relative));
        Type[] handlers = typeof(IUnitOfWork).Assembly.GetTypes().Where(type => type.IsClass && type.Name.EndsWith("CommandHandler", StringComparison.Ordinal)).ToArray();
        Assert.Equal(6, handlers.Length);
        Assert.DoesNotContain(handlers.SelectMany(type => type.GetConstructors()).SelectMany(ctor => ctor.GetParameters()), parameter =>
            parameter.ParameterType.Name.Contains("BusinessIdempotencyStore", StringComparison.Ordinal));
        Assert.Contains("orderpro_persistence_idempotency_write_module = OrderPro.Modules.DataImport.Application.Abstractions.Data.DataImportWriteModule",
            File.ReadAllText(Path.Combine(src, "DataImportPersistence.globalconfig")), StringComparison.Ordinal);
    }
}
