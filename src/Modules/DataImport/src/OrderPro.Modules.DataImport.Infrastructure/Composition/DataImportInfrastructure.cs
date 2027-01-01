using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;
using OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OrderPro.Modules.DataImport.Application.Abstractions.Data;
using OrderPro.Modules.DataImport.Domain.ImportBatches;
using OrderPro.Modules.DataImport.Domain.ImportRecords;
using OrderPro.Modules.DataImport.Domain.SyncCheckpoints;
using OrderPro.Modules.DataImport.Infrastructure.Apply;
using OrderPro.Modules.DataImport.Infrastructure.Database;
using OrderPro.Modules.DataImport.Infrastructure.Extract;
using OrderPro.Modules.DataImport.Infrastructure.Extract.Configuration;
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

        services.AddDiscoveredModuleCommandPersistence(System.Reflection.Assembly.GetExecutingAssembly(),
            databaseConnectionString, Schemas.DataImport);

        services.AddDiscoveredModuleMessaging(System.Reflection.Assembly.GetExecutingAssembly(),
            new ModuleMessagingRoutes("dataimport"), new ModuleMessagingOptions(),
            startWorkers: false);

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
            scanRepositories: true, normalizedSearchParameters: [],
            enforceSchemaOwnership: true, useKeyedReadConnection: true);
        DapperDateOnlyMapping.Register();
        services.AddScoped<EtlPublicationBatchReader>();

        services.Configure<ApplyOptions>(configuration.GetSection(ApplyOptions.SectionName));
        services.AddDiscoveredEtlServices();
        services.AddDiscoveredModuleQuartzJobs(System.Reflection.Assembly.GetExecutingAssembly());
    }
}
// => Migration & Update Database
//dotnet ef migrations add "Create Database" --context DataImportDbContext -o Database/Migrations  --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
//dotnet ef database update --context DataImportDbContext --startup-project ../../../../API/OrderPro.Api/OrderPro.Api.csproj
