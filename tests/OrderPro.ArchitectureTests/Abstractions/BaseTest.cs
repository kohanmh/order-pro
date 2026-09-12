namespace OrderPro.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected const string IdentityNamespace = "OrderPro.Modules.Identity";
    protected const string IdentityIntegrationEventsNamespace = "OrderPro.Modules.Identity.IntegrationEvents";

    protected const string CustomersNamespace = "OrderPro.Modules.Customers";
    protected const string CustomersIntegrationEventsNamespace = "OrderPro.Modules.Customers.IntegrationEvents";
}
#pragma warning restore CA1515