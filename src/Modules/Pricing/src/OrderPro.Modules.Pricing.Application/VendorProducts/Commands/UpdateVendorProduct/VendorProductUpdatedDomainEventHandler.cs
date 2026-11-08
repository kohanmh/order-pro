using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Pricing.Domain.VendorProducts.Events;
using OrderPro.Modules.Pricing.IntegrationEvents;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.UpdateVendorProduct;

internal sealed class VendorProductUpdatedDomainEventHandler(IEventBus bus)
    : DomainEventHandler<VendorProductUpdatedDomainEvent>
{
    public override async Task Handle(
        VendorProductUpdatedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        await bus.PublishAsync(
            new VendorProductUpdatedIntegrationEvent(
                domainEvent.Id,
                domainEvent.OccurredOnUtc,
                domainEvent.VendorProductId,
                domainEvent.VendorId,
                domainEvent.VendorBranchId,
                domainEvent.ProductId,
                domainEvent.VendorSku,
                domainEvent.MinimumQuantity,
                domainEvent.IsActive,
                domainEvent.SourceVersion,
                domainEvent.SourceUpdatedAtUtc),
            cancellationToken);
    }
}
