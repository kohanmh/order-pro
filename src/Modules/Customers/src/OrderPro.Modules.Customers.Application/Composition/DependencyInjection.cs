using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Customers.Application.PublicApi;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddCustomersApplication(this IServiceCollection services)
    {
        services.AddScoped<CustomerApi>();
        services.AddScoped<ICustomerApi>(sp => sp.GetRequiredService<CustomerApi>());
        services.AddScoped<ICustomerDirectoryApi>(sp => sp.GetRequiredService<CustomerApi>());
        services.AddScoped<ICustomerStoreAccessApi>(sp => sp.GetRequiredService<CustomerApi>());
        services.AddScoped<ICustomersImportApi>(sp => sp.GetRequiredService<CustomerApi>());
        services.AddScoped<ICustomerCheckoutApi>(sp => sp.GetRequiredService<CustomerApi>());

        return services;
    }
}
