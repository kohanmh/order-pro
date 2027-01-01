using System.Reflection;
using OrderPro.Modules.Notification.Domain.Deliveries;
using OrderPro.Modules.Notification.Bootstrapper;

namespace OrderPro.Modules.Notification.ArchitectureTests.Abstractions;

#pragma warning disable CA1515
public abstract class BaseTest
{
    protected static readonly Assembly ApplicationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Notification.Application");
    protected static readonly Assembly DomainAssembly = typeof(Delivery).Assembly;
    protected static readonly Assembly InfrastructureAssembly = typeof(OrderPro.Modules.Notification.Infrastructure.Database.NotificationDbContext).Assembly;
    protected static readonly Assembly PresentationAssembly = System.Reflection.Assembly.Load("OrderPro.Modules.Notification.Presentation");
}
#pragma warning restore CA1515
