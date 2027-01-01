using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;
using OrderPro.Modules.DataImport.Infrastructure.Apply;
using OrderPro.Modules.DataImport.Infrastructure.Apply.Brands;
using OrderPro.Modules.DataImport.Infrastructure.Apply.Categories;
using OrderPro.Modules.DataImport.Infrastructure.Apply.Customers;
using OrderPro.Modules.DataImport.Infrastructure.Apply.ProductCategories;
using OrderPro.Modules.DataImport.Infrastructure.Apply.Products;
using OrderPro.Modules.DataImport.Infrastructure.Apply.Stores;
using OrderPro.Modules.DataImport.Infrastructure.Apply.StoreVendorBranches;
using OrderPro.Modules.DataImport.Infrastructure.Database;
using OrderPro.Modules.DataImport.Infrastructure.Extract;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Configuration;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Brands;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Categories;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Customers;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.ProductCategories;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Products;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.Stores;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.StoreVendorBranches;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.VendorPrices;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Readers.VendorProducts;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Source;
using OrderPro.Modules.DataImport.Infrastructure.ImportBatches;
using OrderPro.Modules.DataImport.Infrastructure.ImportRecords;
using OrderPro.Modules.DataImport.Infrastructure.SyncCheckpoints;

namespace OrderPro.Modules.DataImport.Infrastructure;

public static class DataImportInfrastructure
{
    public static void AddDataImportInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        string databaseConnectionString = DbConnectionFactory.GetRequiredConnectionString(configuration, "WriteDatabase");

        services.AddDbContext<DataImportDbContext>((sp, options) =>
            options
                .UseSqlServer(
                    databaseConnectionString,
                    sqlServerOptions => sqlServerOptions
                        .MigrationsHistoryTable(HistoryRepository.DefaultTableName, Schemas.DataImport))
                .AddModuleDomainOutbox<DataImportDbContext>(sp));

        services.AddModuleCommandPersistence<DataImportDbContext, IUnitOfWork, DataImportUnitOfWork>();
        services.AddScoped<IImportBatchCommandRepository, ImportBatchCommandRepository>();
        services.AddScoped<IImportRecordCommandRepository, ImportRecordCommandRepository>();
        services.AddScoped<ISyncCheckpointCommandRepository, SyncCheckpointCommandRepository>();

        services.AddModuleMessaging<DataImportWriteModule, DataImportDbContext, IUnitOfWork>(
            new ModuleMessagingRoutes("dataimport"), new ModuleMessagingOptions(),
            Application.AssemblyReference.Assembly, startWorkers: false);

        services.Configure<SourceOptions>(configuration.GetSection(SourceOptions.SectionName));
        services.Configure<ExtractOptions>(configuration.GetSection(ExtractOptions.SectionName));
        services.AddKeyedScoped<IDbConnectionFactory>(typeof(DataImportSourceQueryModule), (provider, _) =>
        {
            string source = provider.GetRequiredService<IOptions<SourceOptions>>().Value.ConnectionString;
            if (string.IsNullOrWhiteSpace(source))
            {
                throw new InvalidOperationException($"{SourceOptions.SectionName}:ConnectionString is not configured.");
            }
            // Dedicated external publication database; never use the OrderPro write connection.
            return new DbConnectionFactory(source);
        });
        services.AddModuleReadPersistence<DataImportSourceQueryModule>(configuration, "dataimport", "dbo",
            typeof(DataImportInfrastructure).Assembly, scanRepositories: false, normalizedSearchParameters: [],
            enforceSchemaOwnership: true, useKeyedReadConnection: true);
        DapperDateOnlyMapping.Register();
        services.AddScoped<EtlPublicationBatchReader>();
        services.AddScoped<IEtlTableReader, ProductsEtlTableReader>();
        services.AddScoped<IEtlTableReader, CategoriesEtlTableReader>();
        services.AddScoped<IEtlTableReader, BrandsEtlTableReader>();
        services.AddScoped<IEtlTableReader, ProductCategoriesEtlTableReader>();
        services.AddScoped<IEtlTableReader, VendorProductsEtlTableReader>();
        services.AddScoped<IEtlTableReader, VendorPricesEtlTableReader>();
        services.AddScoped<IEtlTableReader, StoresEtlTableReader>();
        services.AddScoped<IEtlTableReader, CustomersEtlTableReader>();
        services.AddScoped<IEtlTableReader, StoreVendorBranchesEtlTableReader>();
        services.ConfigureOptions<ConfigureExtractEtlJob>();

        services.Configure<ApplyOptions>(configuration.GetSection(ApplyOptions.SectionName));
        services.AddScoped<IImportEntityApplicator, BrandsImportApplicator>();
        services.AddScoped<IImportEntityApplicator, CategoriesImportApplicator>();
        services.AddScoped<IImportEntityApplicator, ProductsImportApplicator>();
        services.AddScoped<IImportEntityApplicator, ProductCategoriesImportApplicator>();
        services.AddScoped<IImportEntityApplicator, CustomersImportApplicator>();
        services.AddScoped<IImportEntityApplicator, StoresImportApplicator>();
        services.AddScoped<IImportEntityApplicator, StoreVendorBranchesImportApplicator>();
        services.ConfigureOptions<ConfigureApplyImportJob>();
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context DataImportDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context DataImportDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
