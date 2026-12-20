using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Presentation.Versioning;

namespace OrderPro.Modules.Customers.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddCustomersPresentation(this IServiceCollection services)
    {
        services.AddEndpoints(AssemblyReference.Assembly);
        services.AddApiVersioningConfiguration();

        foreach (Type handler in AssemblyReference.Assembly.GetTypes()
                     .Where(type => type.IsClass && !type.IsAbstract && type.IsAssignableTo(typeof(IIntegrationEventHandler))))
        {
            services.TryAddScoped(handler);
        }

        return services;
    }
}
