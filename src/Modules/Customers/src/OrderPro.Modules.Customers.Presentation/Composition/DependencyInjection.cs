using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Presentation.Versioning;

namespace OrderPro.Modules.Customers.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddCustomersPresentation(this IServiceCollection services, Assembly presentation)
    {
        services.AddEndpoints(presentation);
        services.AddApiVersioningConfiguration();


        return services;
    }
}
