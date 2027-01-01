using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Api.Extensions;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Infrastructure.Caching;
using OrderPro.BuildingBlocks.Application.Composition;
using OrderPro.BuildingBlocks.Infrastructure.Clock;
using OrderPro.BuildingBlocks.Infrastructure.Composition;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class ModulePublicApiRegistrationTests
{
    // Frozen before replacing the manual registrations. Include concrete primary keys,
    // exact aliases and the three provider-owned factory registrations.
    private static readonly (string Module, string Contract, string Implementation, string? AliasOf, bool Factory)[] Expected =
    [
        ("Catalog", "CatalogApi", "CatalogApi", null, false),
        ("Catalog", "ICatalogQueryApi", "CatalogApi", "CatalogApi", false),
        ("Catalog", "ICatalogProductDirectoryApi", "CatalogApi", "CatalogApi", false),
        ("Catalog", "ICatalogProductAccessApi", "CatalogApi", "CatalogApi", false),
        ("Catalog", "ICatalogPromotionApi", "CatalogApi", "CatalogApi", false),
        ("Catalog", "ICatalogImportApi", "CatalogApi", "CatalogApi", false),
        ("Catalog", "ICatalogLookupApi", "CatalogApi", "CatalogApi", false),
        ("Catalog", "ICatalogIntelligenceApi", "CatalogApi", "CatalogApi", false),
        ("Catalog", "ICatalogStorefrontApi", "CatalogStorefrontApi", null, false),
        ("Customers", "CustomerApi", "CustomerApi", null, false),
        ("Customers", "IDiscountAudienceDirectory", "DiscountAudienceDirectory", null, false),
        ("Customers", "ICustomerDirectoryApi", "CustomerApi", "CustomerApi", false),
        ("Customers", "ICustomerStoreAccessApi", "CustomerApi", "CustomerApi", false),
        ("Customers", "ICustomersImportApi", "CustomerApi", "CustomerApi", false),
        ("Customers", "ICustomerCheckoutApi", "CustomerApi", "CustomerApi", false),
        ("Engagement", "IEngagementPricingApi", "EngagementPricingApi", null, false),
        ("Engagement", "IEngagementReservationApi", "EngagementReservationApi", null, false),
        ("FieldSales", "IFieldSalesApi", "FieldSalesApi", null, false),
        ("FieldSales", "IFieldSalesVisitApi", "FieldSalesVisitApi", null, false),
        ("Finance", "IFinanceApi", "FinanceApi", null, false),
        ("Identity", "IIdentityCategoryGrantApi", "IdentityCategoryGrantApi", null, false),
        ("Identity", "IIdentityUserDirectoryApi", "IdentityUserDirectoryApi", null, false),
        ("Identity", "IIdentityRuntimeSettingsApi", "IdentityRuntimeSettingsApi", null, false),
        ("Identity", "IIdentityPostalInquiryApi", "IdentityPostalInquiryApi", null, false),
        ("Identity", "IIdentityNotificationDirectoryApi", "IdentityNotificationDirectoryApi", null, true),
        ("Inventory", "IInventoryAvailabilityApi", "InventoryApi", null, false),
        ("Inventory", "InventoryReadApi", "InventoryReadApi", null, false),
        ("Inventory", "IInventoryAssistantApi", "InventoryReadApi", "InventoryReadApi", false),
        ("Inventory", "IInventoryIntelligenceApi", "InventoryReadApi", "InventoryReadApi", false),
        ("Inventory", "IStoreSellableInventoryApi", "StoreSellableInventoryApi", null, false),
        ("Inventory", "IDistributorStockReservationApi", "DistributorStockReservationApi", null, false),
        ("MarketingIntel", "IMarketingSegmentAudienceApi", "MarketingSegmentAudienceApi", null, false),
        ("MarketingIntel", "IMarketingEventIntakeApi", "MarketingEventIntakeApi", null, false),
        ("MarketingIntel", "IMarketingDeliveryApi", "MarketingDeliveryApi", null, true),
        ("Notification", "INotificationApi", "NotificationApi", null, false),
        ("Notification", "INotificationSendApi", "NotificationSendApi", null, false),
        ("Notification", "INotificationReminderApi", "NotificationReminderApi", null, true),
        ("Notification", "INotificationSelfFollowupApi", "NotificationSelfFollowupApi", null, false),
        ("Ordering", "IOrderingPromotionCartApi", "OrderingPromotionCartApi", null, false),
        ("Ordering", "IOrderingCartApi", "OrderingCartApi", null, false),
        ("Ordering", "IOrderingOfferCartApi", "OrderingOfferCartApi", null, false),
        ("Ordering", "IOrderingPurchaseHistoryApi", "OrderingPurchaseHistoryApi", null, false),
        ("Ordering", "IOrderingApi", "OrderingApi", null, false),
        ("Ordering", "IOrderingMethodsApi", "OrderingApi", "IOrderingApi", false),
        ("Ordering", "IOrderingFulfillmentLookupApi", "OrderingApi", "IOrderingApi", false),
        ("Ordering", "IOrderingVisitOrdersApi", "OrderingApi", "IOrderingApi", false),
        ("Ordering", "IOrderingOrderItemDirectoryApi", "OrderingOrderItemDirectoryApi", null, false),
        ("Ordering", "IOrderingIntelligenceApi", "OrderingIntelligenceApi", null, false),
        ("Pricing", "PricingApi", "PricingApi", null, false),
        ("Pricing", "IPricingQueryApi", "PricingApi", "PricingApi", false),
        ("Pricing", "IPricingVendorDirectoryApi", "PricingApi", "PricingApi", false),
        ("Pricing", "IPricingAvailabilityApi", "PricingApi", "PricingApi", false),
        ("Pricing", "IPricingOfferApi", "PricingApi", "PricingApi", false),
        ("Pricing", "IPricingCoverageApi", "PricingApi", "PricingApi", false),
        ("Pricing", "IPricingImportApi", "PricingApi", "PricingApi", false),
        ("SalesAi", "ISalesAiFieldSalesApi", "SalesAiFieldSalesApi", null, false)
    ];

    [Fact]
    public void Host_registration_preserves_every_public_contract_exact_scope_and_alias()
    {
        using var configuration = new ConfigurationManager();
        configuration["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=test;User ID=fixture_read;Password=unused";
        configuration["ConnectionStrings:WriteDatabase"] = "Server=(local);Database=test;Integrated Security=true";
        IServiceCollection services = new ServiceCollection().AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddHttpContextAccessor();
        services.AddAuthorization();
        services.AddMemoryCache();
        services.AddDistributedMemoryCache();
        services.AddSingleton<ICacheService, CacheService>();
        IModuleBootstrapper[] modules = ModuleRegistrationExtensions.DiscoverModules();
        services.AddApplication([.. modules.Select(module => module.ApplicationAssembly)]);
        services.AddOrderProModules(modules, module => configuration.ForModule(module.Name));

        ServiceDescriptor[] publicApis = [.. services.Where(descriptor =>
            !descriptor.IsKeyedService && descriptor.ServiceType.Assembly.GetName().Name is string name
            && name.StartsWith("OrderPro.Modules.", StringComparison.Ordinal)
            && name.EndsWith(".PublicApi", StringComparison.Ordinal))];
        Assert.Equal(52, publicApis.Length);
        Assert.Equal(Expected.Where(item => item.Contract != item.Implementation)
                .Select(item => item.Module + "." + item.Contract).Order(StringComparer.Ordinal),
            publicApis.Select(descriptor => descriptor.ServiceType.Assembly.GetName().Name!.Split('.')[2]
                + "." + descriptor.ServiceType.Name).Order(StringComparer.Ordinal));

        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        using IServiceScope first = provider.CreateScope();
        using IServiceScope second = provider.CreateScope();

        Dictionary<(string Module, string Contract), object> instances = [];
        foreach ((string module, string contract, string implementation, string? alias, bool factory) in Expected)
        {
            ServiceDescriptor descriptor = Assert.Single(services, descriptor => !descriptor.IsKeyedService
                && descriptor.ServiceType.Name == contract
                && descriptor.ServiceType.Assembly.GetName().Name!.StartsWith($"OrderPro.Modules.{module}.", StringComparison.Ordinal));
            Assert.Equal(ServiceLifetime.Scoped, descriptor.Lifetime);
            if (factory || alias is not null)
            {
                Assert.NotNull(descriptor.ImplementationFactory);
            }
            else
            {
                Assert.Equal(implementation, descriptor.ImplementationType?.Name);
            }

            object instance = first.ServiceProvider.GetRequiredService(descriptor.ServiceType);
            Assert.Equal(implementation, instance.GetType().Name);
            Assert.StartsWith($"OrderPro.Modules.{module}.", instance.GetType().Assembly.GetName().Name);
            Assert.Same(instance, first.ServiceProvider.GetRequiredService(descriptor.ServiceType));
            Assert.NotSame(instance, second.ServiceProvider.GetRequiredService(descriptor.ServiceType));
            instances.Add((module, contract), instance);
        }

        foreach ((string module, string contract, _, string? alias, _) in Expected.Where(item => item.AliasOf is not null))
        {
            Assert.Same(instances[(module, alias!)], instances[(module, contract)]);
        }
    }

    [Fact]
    public void Discovery_rejects_foreign_assemblies_and_duplicate_registrations_without_partial_changes()
    {
        var services = new ServiceCollection();
        Assert.Throws<InvalidOperationException>(() => services.AddModulePublicApis(typeof(ModulePublicApiRegistrationTests).Assembly));
        Assert.Empty(services);

        IModuleBootstrapper catalog = Assert.Single(ModuleRegistrationExtensions.DiscoverModules(), module => module.Name == "catalog");
        services.AddModulePublicApis(catalog.ApplicationAssembly);
        Assert.Equal(9, services.Count);
        ServiceDescriptor[] original = [.. services];
        Assert.Throws<InvalidOperationException>(() => services.AddModulePublicApis(catalog.ApplicationAssembly));
        Assert.Equal(original, services);
    }
}
