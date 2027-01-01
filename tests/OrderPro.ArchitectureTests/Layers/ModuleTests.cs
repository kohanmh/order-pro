using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Customers.Domain.Customers;
using System.Reflection;
using NetArchTest.Rules;
using OrderPro.ArchitectureTests.Abstractions;
using OrderPro.Modules.Customers.Bootstrapper;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Identity.Infrastructure;
using OrderPro.Modules.Ordering.Infrastructure;
using OrderPro.Modules.Pricing.Infrastructure;
using OrderPro.Modules.Inventory.Infrastructure;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Finance.Infrastructure;
using OrderPro.Modules.FieldSales.Infrastructure;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.Engagement.Infrastructure;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Bootstrapper;
using OrderPro.Modules.MarketingIntel.Domain;
using OrderPro.Modules.MarketingIntel.Bootstrapper;
using OrderPro.Modules.Assistant.Domain;
using OrderPro.Modules.Assistant.Domain.Conversations;
using OrderPro.Modules.Assistant.Bootstrapper;
using OrderPro.Modules.SalesAi.Domain.Policies;
using OrderPro.Modules.SalesAi.Bootstrapper;
using OrderPro.Modules.MarketingIntel.Domain.Campaigns;

namespace OrderPro.ArchitectureTests.Layers;

public class ModuleTests : BaseTest
{
    [Fact]
    public void IdentityModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [CustomersNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FinanceNamespace, FieldSalesNamespace, EngagementNamespace, NotificationNamespace, MarketingIntelNamespace, AssistantNamespace, SalesAiNamespace];
        string[] integrationEventsModules =
        [
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace,
            FieldSalesIntegrationEventsNamespace,
            EngagementIntegrationEventsNamespace
        ];
        string[] publicApiModules =
        [
            IdentityPublicApiNamespace,
            NotificationPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            PricingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace
        ];

        List<Assembly> identityAssemblies =
        [
            typeof(User).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.Identity.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.Identity.Presentation"),
            typeof(IdentityInfrastructure).Assembly,
            typeof(OrderPro.Modules.Identity.Bootstrapper.IdentityModule).Assembly
        ];

        Types.InAssemblies(identityAssemblies)
            .That()
            .DoNotHaveDependencyOnAny([.. integrationEventsModules, .. publicApiModules])
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void CustomersModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FinanceNamespace, FieldSalesNamespace, MarketingIntelNamespace, AssistantNamespace, SalesAiNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace
        ];
        string[] publicApiModules =
        [
            IdentityPublicApiNamespace,
            CatalogPublicApiNamespace,
            OrderingPublicApiNamespace,
            PricingPublicApiNamespace,
            InventoryPublicApiNamespace
        ];

        List<Assembly> customersAssemblies =
        [
            typeof(Customer).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.Customers.Presentation"),
            typeof(CustomersDbContext).Assembly,
            typeof(CustomersModule).Assembly
        ];

        Types.InAssemblies(customersAssemblies)
            .That()
            .DoNotHaveDependencyOnAny([.. integrationEventsModules, .. publicApiModules])
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void CatalogModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FinanceNamespace, FieldSalesNamespace, MarketingIntelNamespace, AssistantNamespace, SalesAiNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace
        ];
        string[] publicApiModules =
        [
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            OrderingPublicApiNamespace,
            PricingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace
        ];

        List<Assembly> catalogAssemblies =
        [
            typeof(Brand).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.Catalog.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.Catalog.Presentation"),
            typeof(CatalogInfrastructure).Assembly,
            typeof(OrderPro.Modules.Catalog.Bootstrapper.CatalogModule).Assembly
        ];

        Types.InAssemblies(catalogAssemblies)
            .That()
            .DoNotHaveDependencyOnAny([.. integrationEventsModules, .. publicApiModules])
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void OrderingModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, PricingNamespace, InventoryNamespace, FinanceNamespace, FieldSalesNamespace, MarketingIntelNamespace, AssistantNamespace, SalesAiNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace,
            NotificationIntegrationEventsNamespace
        ];
        string[] publicApiModules =
        [
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            PricingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace,
            FieldSalesPublicApiNamespace
        ];

        List<Assembly> orderingAssemblies =
        [
            typeof(Order).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.Ordering.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.Ordering.Presentation"),
            typeof(OrderingInfrastructure).Assembly
        ];

        Types.InAssemblies(orderingAssemblies)
            .That()
            .DoNotHaveDependencyOnAny([.. integrationEventsModules, .. publicApiModules])
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void PricingModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, OrderingNamespace, InventoryNamespace, FinanceNamespace, FieldSalesNamespace, MarketingIntelNamespace, AssistantNamespace, SalesAiNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace
        ];
        string[] publicApiModules =
        [
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            InventoryPublicApiNamespace,
            OrderingPublicApiNamespace,
            FieldSalesPublicApiNamespace
        ];

        List<Assembly> pricingAssemblies =
        [
            typeof(Vendor).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.Pricing.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.Pricing.Presentation"),
            typeof(PricingInfrastructure).Assembly
        ];

        Types.InAssemblies(pricingAssemblies)
            .That()
            .DoNotHaveDependencyOnAny([.. integrationEventsModules, .. publicApiModules])
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void InventoryModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, FinanceNamespace, FieldSalesNamespace, MarketingIntelNamespace, AssistantNamespace, SalesAiNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace
        ];
        string[] publicApiModules =
        [
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            PricingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace,
            OrderingPublicApiNamespace
        ];

        List<Assembly> inventoryAssemblies =
        [
            typeof(Warehouse).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.Inventory.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.Inventory.Presentation"),
            typeof(InventoryInfrastructure).Assembly
        ];

        Types.InAssemblies(inventoryAssemblies)
            .That()
            .DoNotHaveDependencyOnAny([.. integrationEventsModules, .. publicApiModules])
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void FinanceModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FieldSalesNamespace, MarketingIntelNamespace, AssistantNamespace, SalesAiNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace
        ];
        string[] publicApiModules =
        [
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            PricingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace
        ];

        List<Assembly> financeAssemblies =
        [
            typeof(Invoice).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.Finance.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.Finance.Presentation"),
            typeof(FinanceInfrastructure).Assembly
        ];

        Types.InAssemblies(financeAssemblies)
            .That()
            .DoNotHaveDependencyOnAny([.. integrationEventsModules, .. publicApiModules])
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void FieldSalesModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FinanceNamespace, MarketingIntelNamespace, AssistantNamespace, SalesAiNamespace, NotificationNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace
        ];
        string[] publicApiModules =
        [
            NotificationPublicApiNamespace,
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            PricingPublicApiNamespace,
            OrderingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace
        ];

        List<Assembly> fieldSalesAssemblies =
        [
            typeof(SalesRoute).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.FieldSales.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.FieldSales.Presentation"),
            typeof(FieldSalesInfrastructure).Assembly
        ];

        Types.InAssemblies(fieldSalesAssemblies)
            .That()
            .DoNotHaveDependencyOnAny([.. integrationEventsModules, .. publicApiModules])
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void EngagementModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FieldSalesNamespace, MarketingIntelNamespace, AssistantNamespace, SalesAiNamespace, NotificationNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace,
            FieldSalesIntegrationEventsNamespace
        ];
        string[] publicApiModules =
        [
            NotificationPublicApiNamespace,
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            PricingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace,
            OrderingPublicApiNamespace,
            "OrderPro.Modules.MarketingIntel.PublicApi"
        ];

        List<Assembly> engagementAssemblies =
        [
            typeof(Discount).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.Engagement.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.Engagement.Presentation"),
            typeof(EngagementInfrastructure).Assembly,
            typeof(OrderPro.Modules.Engagement.Bootstrapper.EngagementModule).Assembly
        ];

        Types.InAssemblies(engagementAssemblies)
            .That()
            .DoNotHaveDependencyOnAny([.. integrationEventsModules, .. publicApiModules])
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void NotificationModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules =
        [
            IdentityNamespace,
            CustomersNamespace,
            CatalogNamespace,
            OrderingNamespace,
            PricingNamespace,
            InventoryNamespace,
            FinanceNamespace,
            FieldSalesNamespace,
            EngagementNamespace,
            MarketingIntelNamespace,
            AssistantNamespace,
            SalesAiNamespace
        ];
        string[] publicApiModules =
        [
            "OrderPro.Modules.MarketingIntel.PublicApi",
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            PricingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace
        ];

        List<Assembly> notificationAssemblies =
        [
            typeof(Delivery).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.Notification.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.Notification.Presentation"),
            typeof(NotificationModule).Assembly,
            typeof(Modules.Notification.Infrastructure.Database.NotificationDbContext).Assembly
        ];

        Types.InAssemblies(notificationAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(publicApiModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void MarketingIntelModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules =
        [
            IdentityNamespace,
            CustomersNamespace,
            CatalogNamespace,
            OrderingNamespace,
            PricingNamespace,
            InventoryNamespace,
            FinanceNamespace,
            FieldSalesNamespace,
            EngagementNamespace,
            NotificationNamespace,
            AssistantNamespace,
            SalesAiNamespace
        ];
        string[] publicApiModules =
        [
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            PricingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace,
            OrderingPublicApiNamespace
        ];

        List<Assembly> assemblies =
        [
            typeof(IntelCampaign).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.MarketingIntel.Presentation"),
            typeof(Modules.MarketingIntel.Infrastructure.Database.MarketingIntelDbContext).Assembly,
            typeof(MarketingIntelModule).Assembly
        ];

        Types.InAssemblies(assemblies)
            .That()
            .DoNotHaveDependencyOnAny(publicApiModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void AssistantModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules =
        [
            IdentityNamespace,
            CustomersNamespace,
            CatalogNamespace,
            OrderingNamespace,
            PricingNamespace,
            InventoryNamespace,
            FinanceNamespace,
            FieldSalesNamespace,
            EngagementNamespace,
            NotificationNamespace,
            MarketingIntelNamespace,
            SalesAiNamespace
        ];
        string[] publicApiModules =
        [
            NotificationPublicApiNamespace,
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            PricingPublicApiNamespace,
            OrderingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace,
            FinancePublicApiNamespace,
            FieldSalesPublicApiNamespace,
            "OrderPro.Modules.MarketingIntel.PublicApi", "OrderPro.Modules.SalesAi.PublicApi"
        ];

        List<Assembly> assemblies =
        [
            typeof(Conversation).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.Assistant.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.Assistant.Presentation"),
            typeof(AssistantModule).Assembly
        ];

        Types.InAssemblies(assemblies)
            .That()
            .DoNotHaveDependencyOnAny(publicApiModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void SalesAiModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules =
        [
            IdentityNamespace,
            CustomersNamespace,
            CatalogNamespace,
            OrderingNamespace,
            PricingNamespace,
            InventoryNamespace,
            FinanceNamespace,
            FieldSalesNamespace,
            EngagementNamespace,
            NotificationNamespace,
            MarketingIntelNamespace,
            AssistantNamespace
        ];
        string[] publicApiModules =
        [
            NotificationPublicApiNamespace,
            IdentityPublicApiNamespace,
            CustomersPublicApiNamespace,
            CatalogPublicApiNamespace,
            PricingPublicApiNamespace,
            EngagementPublicApiNamespace,
            InventoryPublicApiNamespace, OrderingPublicApiNamespace
        ];

        List<Assembly> assemblies =
        [
            typeof(SalesPolicy).Assembly,
            System.Reflection.Assembly.Load("OrderPro.Modules.SalesAi.Application"),
            System.Reflection.Assembly.Load("OrderPro.Modules.SalesAi.Presentation"),
            typeof(SalesAiModule).Assembly,
            typeof(OrderPro.Modules.SalesAi.Infrastructure.DependencyInjection).Assembly
        ];

        Types.InAssemblies(assemblies)
            .That()
            .DoNotHaveDependencyOnAny(publicApiModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }
}
