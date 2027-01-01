using OrderPro.BuildingBlocks.Infrastructure.Composition;
using OrderPro.Modules.Ordering.PublicApi.Intelligence;
using OrderPro.Modules.Ordering.Application.PublicApi;
using OrderPro.Modules.Ordering.PublicApi;
using OrderPro.Modules.Ordering.PublicApi.OrderItems;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Infrastructure.Outbox;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Ordering.Infrastructure;
using OrderPro.Modules.Ordering.IntegrationEvents;
using OrderPro.Modules.Ordering.Presentation.Sagas.PlaceOrder;

namespace OrderPro.Modules.Ordering.Bootstrapper;

public static class OrderingModule
{
    public static IServiceCollection AddOrderingModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddEndpoints(ModuleAssemblyDiscovery.PresentationOf<OrderingBootstrapper>());
        services.AddApiVersioningConfiguration();
        services.AddOrderingInfrastructure(configuration);
        services.AddScoped<IOrderingPromotionCartApi, OrderingPromotionCartApi>();
        services.AddScoped<IOrderingCartApi, OrderingCartApi>();
        services.AddScoped<IOrderingOfferCartApi, OrderingOfferCartApi>();
        services.AddScoped<IOrderingPurchaseHistoryApi, OrderingPurchaseHistoryApi>();
        services.AddScoped<IOrderingApi, OrderingApi>();
        services.AddScoped<IOrderingMethodsApi>(sp => sp.GetRequiredService<IOrderingApi>());
        services.AddScoped<IOrderingFulfillmentLookupApi>(sp => sp.GetRequiredService<IOrderingApi>());
        services.AddScoped<IOrderingVisitOrdersApi>(sp => sp.GetRequiredService<IOrderingApi>());
        services.AddScoped<IOrderingOrderItemDirectoryApi, OrderingOrderItemDirectoryApi>();
        services.AddScoped<IOrderingIntelligenceApi, OrderingIntelligenceApi>();
        return services;
    }

    public static Action<IRegistrationConfigurator, string> ConfigureConsumers(string redisConnectionString, IConfiguration configuration)
    {
        return (registration, instanceId) =>
        {
            registration
                .AddSagaStateMachine<PlaceOrderSaga, PlaceOrderSagaState>()
                .Endpoint(c => c.InstanceId = instanceId)
                .RedisRepository(redisConnectionString);

            OrderingInfrastructure.ConfigureConsumers(registration, instanceId, OrderingInfrastructure.GetOrderingMessagingOptions(configuration));
        };
    }

}
