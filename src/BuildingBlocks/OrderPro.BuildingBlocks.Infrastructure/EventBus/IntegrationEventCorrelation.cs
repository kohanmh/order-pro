using System.Reflection;

namespace OrderPro.BuildingBlocks.Infrastructure.EventBus;

internal static class IntegrationEventCorrelation
{
    internal static Guid? ReadGuid(object message, string propertyName)
    {
        PropertyInfo? property = message.GetType().GetProperty(propertyName);
        return property?.GetValue(message) is Guid value && value != Guid.Empty ? value : null;
    }
}
