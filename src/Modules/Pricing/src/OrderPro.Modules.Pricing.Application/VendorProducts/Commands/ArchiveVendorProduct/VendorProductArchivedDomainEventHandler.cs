using OrderPro.BuildingBlocks.Application.EventBus;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.Pricing.Domain.VendorProducts.Events;
using OrderPro.Modules.Pricing.IntegrationEvents;

namespace OrderPro.Modules.Pricing.Application.VendorProducts.Commands.ArchiveVendorProduct;

internal sealed class VendorProductArchivedDomainEventHandler(IEventBus bus)
    : DomainEventHandler<VendorProductArchivedDomainEvent>
{
    public override async Task Handle(
        VendorProductArchivedDomainEvent domainEvent,
        CancellationToken cancellationToken = default)
    {
        await bus.PublishAsync(
            new VendorProductArchivedIntegrationEvent(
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
