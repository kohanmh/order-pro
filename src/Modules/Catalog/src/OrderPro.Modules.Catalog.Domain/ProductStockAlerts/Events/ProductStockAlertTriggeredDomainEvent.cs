namespace OrderPro.Modules.Catalog.Domain.ProductStockAlerts.Events;

public sealed class ProductStockAlertTriggeredDomainEvent(Guid alertId, DateTime occurredOnUtc)
    : DomainEvent(Guid.NewGuid(), occurredOnUtc)
{
    public Guid AlertId { get; } = alertId;
}
