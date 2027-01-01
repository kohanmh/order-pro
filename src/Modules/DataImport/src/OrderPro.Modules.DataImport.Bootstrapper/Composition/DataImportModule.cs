using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.DataImport.Infrastructure;

namespace OrderPro.Modules.DataImport.Bootstrapper;

public static class DataImportModule
{
    public static IServiceCollection AddDataImportModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDataImportInfrastructure(configuration);
        return services;
    }
}