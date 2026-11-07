using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Pricing.Domain.VendorProducts.Events;
using OrderPro.Modules.Pricing.IntegrationEvents;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.CreateVendorProduct;

internal sealed class VendorProductCreatedDomainEventHandler(IEventBus bus)
    : DomainEventHandler<VendorProductCreatedDomainEvent>
{
    public override async Task Handle(
        VendorProductCreatedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        await bus.PublishAsync(
            new VendorProductCreatedIntegrationEvent(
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
