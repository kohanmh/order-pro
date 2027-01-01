using OrderPro.Modules.Catalog.Bootstrapper;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Engagement.Bootstrapper;
using OrderPro.Modules.MarketingIntel.Bootstrapper;
using OrderPro.Modules.Assistant.Bootstrapper;
using OrderPro.Modules.SalesAi.Bootstrapper;
using OrderPro.Modules.Notification.Bootstrapper;
using OrderPro.Modules.FieldSales.Bootstrapper;
using OrderPro.Modules.Finance.Bootstrapper;
using OrderPro.Modules.Identity.Bootstrapper;
using OrderPro.Modules.Inventory.Bootstrapper;
using OrderPro.Modules.Ordering.Bootstrapper;
using OrderPro.Modules.Pricing.Bootstrapper;
using OrderPro.Modules.DataImport.Bootstrapper;

namespace OrderPro.Api.Extensions;

internal static class ModuleRegistrationExtensions
{
    internal static void AddOrderProModules(this IServiceCollection services, IConfiguration configuration, IConfiguration customersConfiguration)
    {
        services.AddIdentityModule(configuration.ForModule("identity"));
        services.AddCustomersModule(customersConfiguration);
        services.AddCatalogModule(configuration.ForModule("catalog"));
        services.AddOrderingModule(configuration.ForModule("ordering"));
        services.AddPricingModule(configuration.ForModule("pricing"));
        services.AddInventoryModule(configuration.ForModule("inventory"));
        services.AddFinanceModule(configuration.ForModule("finance"));
        services.AddFieldSalesModule(configuration.ForModule("fieldsales"));
        services.AddEngagementModule(configuration.ForModule("engagement"));
        services.AddNotificationModule(configuration.ForModule("notification"));
        services.AddMarketingIntelModule(configuration.ForModule("marketingintel"));
        services.AddAssistantModule(configuration.ForModule("assistant"));
        services.AddSalesAiModule(configuration.ForModule("salesai"));
        services.AddDataImportModule(configuration.ForModule("dataImport"));
    }
}
