using System.Reflection;
using NetArchTest.Rules;
using OrderPro.ArchitectureTests.Abstractions;
using OrderPro.Modules.Catalog.Domain.Brands;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Infrastructure;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Identity.Domain.Users;
using OrderPro.Modules.Identity.Infrastructure;
using OrderPro.Modules.Ordering.Domain.Orders;
using OrderPro.Modules.Ordering.Infrastructure;
using OrderPro.Modules.Pricing.Domain.Vendors;
using OrderPro.Modules.Pricing.Infrastructure;
using OrderPro.Modules.Inventory.Infrastructure;
using OrderPro.Modules.Inventory.Domain.Warehouses;
using OrderPro.Modules.Finance.Domain.Invoices;
using OrderPro.Modules.Finance.Infrastructure;
using OrderPro.Modules.FieldSales.Infrastructure;
using OrderPro.Modules.FieldSales.Domain.SalesRoutes;
using OrderPro.Modules.Engagement.Infrastructure;
using OrderPro.Modules.Engagement.Domain.Discounts;

namespace OrderPro.ArchitectureTests.Layers;

public class ModuleTests : BaseTest
{
    [Fact]
    public void IdentityModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [CustomersNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FinanceNamespace, FieldSalesNamespace, EngagementNamespace];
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

        List<Assembly> identityAssemblies =
        [
            typeof(User).Assembly,
            Modules.Identity.Application.AssemblyReference.Assembly,
            Modules.Identity.Presentation.AssemblyReference.Assembly,
            typeof(IdentityModule).Assembly
        ];

        Types.InAssemblies(identityAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void CustomersModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FinanceNamespace, FieldSalesNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace
        ];

        List<Assembly> customersAssemblies =
        [
            typeof(Customer).Assembly,
            Modules.Customers.Application.AssemblyReference.Assembly,
            Modules.Customers.Presentation.AssemblyReference.Assembly,
            typeof(CustomersModule).Assembly
        ];

        Types.InAssemblies(customersAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void CatalogModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FinanceNamespace, FieldSalesNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace
        ];

        List<Assembly> catalogAssemblies =
        [
            typeof(Brand).Assembly,
            Modules.Catalog.Application.AssemblyReference.Assembly,
            Modules.Catalog.Presentation.AssemblyReference.Assembly,
            typeof(CatalogModule).Assembly
        ];

        Types.InAssemblies(catalogAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void OrderingModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, PricingNamespace, InventoryNamespace, FinanceNamespace, FieldSalesNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace
        ];

        List<Assembly> orderingAssemblies =
        [
            typeof(Order).Assembly,
            Modules.Ordering.Application.AssemblyReference.Assembly,
            Modules.Ordering.Presentation.AssemblyReference.Assembly,
            typeof(OrderingModule).Assembly
        ];

        Types.InAssemblies(orderingAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void PricingModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, OrderingNamespace, InventoryNamespace, FinanceNamespace, FieldSalesNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace
        ];

        List<Assembly> pricingAssemblies =
        [
            typeof(Vendor).Assembly,
            Modules.Pricing.Application.AssemblyReference.Assembly,
            Modules.Pricing.Presentation.AssemblyReference.Assembly,
            typeof(PricingModule).Assembly
        ];

        Types.InAssemblies(pricingAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void InventoryModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, FinanceNamespace, FieldSalesNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            FinanceIntegrationEventsNamespace
        ];

        List<Assembly> inventoryAssemblies =
        [
            typeof(Warehouse).Assembly,
            Modules.Inventory.Application.AssemblyReference.Assembly,
            Modules.Inventory.Presentation.AssemblyReference.Assembly,
            typeof(InventoryModule).Assembly
        ];

        Types.InAssemblies(inventoryAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void FinanceModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FieldSalesNamespace];
        string[] integrationEventsModules =
        [
            IdentityIntegrationEventsNamespace,
            CustomersIntegrationEventsNamespace,
            CatalogIntegrationEventsNamespace,
            OrderingIntegrationEventsNamespace,
            PricingIntegrationEventsNamespace,
            InventoryIntegrationEventsNamespace
        ];

        List<Assembly> financeAssemblies =
        [
            typeof(Invoice).Assembly,
            Modules.Finance.Application.AssemblyReference.Assembly,
            Modules.Finance.Presentation.AssemblyReference.Assembly,
            typeof(FinanceModule).Assembly
        ];

        Types.InAssemblies(financeAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void FieldSalesModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FinanceNamespace];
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

        List<Assembly> fieldSalesAssemblies =
        [
            typeof(SalesRoute).Assembly,
            Modules.FieldSales.Application.AssemblyReference.Assembly,
            Modules.FieldSales.Presentation.AssemblyReference.Assembly,
            typeof(FieldSalesModule).Assembly
        ];

        Types.InAssemblies(fieldSalesAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void EngagementModule_ShouldNotHaveDependencyOn_AnyOtherModule()
    {
        string[] otherModules = [IdentityNamespace, CustomersNamespace, CatalogNamespace, OrderingNamespace, PricingNamespace, InventoryNamespace, FieldSalesNamespace];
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

        List<Assembly> engagementAssemblies =
        [
            typeof(Discount).Assembly,
            Modules.Engagement.Application.AssemblyReference.Assembly,
            Modules.Engagement.Presentation.AssemblyReference.Assembly,
            typeof(EngagementModule).Assembly
        ];

        Types.InAssemblies(engagementAssemblies)
            .That()
            .DoNotHaveDependencyOnAny(integrationEventsModules)
            .Should()
            .NotHaveDependencyOnAny(otherModules)
            .GetResult()
            .ShouldBeSuccessful();
    }
}